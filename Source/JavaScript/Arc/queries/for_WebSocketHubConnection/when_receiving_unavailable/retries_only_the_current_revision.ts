// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { WebSocketHubConnection, type HubMessage } from '../../WebSocketHubConnection.js';
import { a_web_socket_hub_connection } from '../given/a_web_socket_hub_connection.js';

describe('when a WebSocket subscription receives Unavailable', given(a_web_socket_hub_connection, context => {
    const request = { queryName: 'Items' };
    let callback: sinon.SinonStub;
    let clock: sinon.SinonFakeTimers;

    const subscribes = () => context.fakeSocket.send.args.map(([raw]) => JSON.parse(raw) as HubMessage)
        .filter(message => message.type === 'Subscribe');
    const connected = (supportsUnavailable?: boolean) => context.simulateMessage({
        type: 'Connected', supportsSubscriptionRevisions: true, supportsUnavailable, keepAliveIntervalMs: 0,
    });
    const unavailable = (revision?: number) => context.simulateMessage({ type: 'Unavailable', queryId: 'first', revision });

    beforeEach(() => {
        context.setup();
        clock = sinon.useFakeTimers();
        sinon.stub(Math, 'random').returns(0.5);
        callback = sinon.stub();
        context.connection = new WebSocketHubConnection('ws://localhost/hub?existing=1', '', undefined, context.policy);
        context.connection.subscribe('first', request, callback);
        context.simulateOpenWithoutAnnouncement();
    });

    afterEach(() => {
        context.connection.dispose();
        clock.restore();
        sinon.restore();
    });

    it('opts in, leaves siblings alone, deduplicates notices and retries with a fresh revision', () => {
        connected(true);
        context.connection.subscribe('sibling', request, sinon.stub());
        const first = subscribes()[0];
        const url = new URL(context.WebSocketStub.firstCall.args[0]);
        expect(url.searchParams.get('existing')).toBe('1');
        expect(url.searchParams.get('supportsUnavailable')).toBe('true');

        unavailable(first.revision);
        unavailable(first.revision);
        clock.tick(1499);
        expect(subscribes()).toHaveLength(2);
        expect(callback.callCount).toBe(0);
        clock.tick(1);
        expect(subscribes().map(message => message.queryId)).toEqual(['first', 'sibling', 'first']);
        const retry = subscribes()[2];
        expect(retry.revision).toBeGreaterThan(first.revision!);
        expect(retry.payload).toEqual(request);
        unavailable(first.revision);
        clock.tick(3000);
        expect(subscribes()).toHaveLength(3);
        context.simulateMessage({ type: 'QueryResult', queryId: 'first', revision: retry.revision, payload: { data: ['allowed'] } });
        expect(callback.args).toEqual([[{ data: ['allowed'] }]]);
    });

    for (const action of ['unsubscribe', 'replace', 'dispose', 'denial', 'validation']) {
        it(`cancels the pending retry on ${action}`, () => {
            connected(true);
            const { revision } = subscribes()[0];
            unavailable(revision);
            switch (action) {
                case 'unsubscribe': context.connection.unsubscribe('first'); break;
                case 'replace': context.connection.subscribe('first', request, sinon.stub()); break;
                case 'dispose': context.connection.dispose(); break;
                case 'denial': context.simulateMessage({ type: 'Unauthorized', queryId: 'first', revision }); break;
                case 'validation': context.simulateMessage({ type: 'QueryResult', queryId: 'first', revision, payload: { isValid: false } }); break;
            }
            clock.tick(3000);
            expect(subscribes()).toHaveLength(action === 'replace' ? 2 : 1);
        });
    }

    for (const late of [false, true]) {
        it(`keeps the existing subscription usable without negotiated revisioned Unavailable (late: ${late})`, () => {
            if (late) clock.tick(1000);
            connected(late ? true : undefined);
            const { revision } = subscribes()[0];
            expect(revision === undefined).toBe(late);
            unavailable(revision);
            clock.tick(3000);
            expect(subscribes()).toHaveLength(1);
            context.simulateMessage({ type: 'QueryResult', queryId: 'first', revision, payload: { data: ['allowed'] } });
            expect(callback.callCount).toBe(1);
        });
    }

    it('does not replay a suspended subscription on reconnect before its delay expires', () => {
        connected(true);
        const { revision } = subscribes()[0];
        unavailable(revision);
        context.simulateClose();
        context.fakeSocket.readyState = WebSocket.CONNECTING;
        context.policy.schedule.lastCall.args[0]();
        context.simulateOpenWithoutAnnouncement();
        connected(true);
        expect(subscribes()).toHaveLength(1);
        clock.tick(1500);
        expect(subscribes()).toHaveLength(2);
        expect(subscribes()[1].revision).toBeGreaterThan(revision!);
    });
}));
