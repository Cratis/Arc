// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { ServerSentEventHubConnection } from '../../ServerSentEventHubConnection.js';
import { a_server_sent_event_hub_connection } from '../given/a_server_sent_event_hub_connection.js';

describe('when an SSE subscription receives Unavailable', given(a_server_sent_event_hub_connection, context => {
    const request = { queryName: 'Items' };
    let callback: sinon.SinonStub;
    let clock: sinon.SinonFakeTimers;
    let openStream: sinon.SinonSpy;

    const subscribes = () => context.fetchStub.args.filter(([url]) => url === '/subscribe')
        .map(([, options]) => JSON.parse(options.body) as { queryId: string; request: unknown; revision: number; connectionId: string });
    const connected = (id = 'connection', supportsUnavailable?: boolean) => context.simulateMessage({
        type: 'Connected', payload: id, supportsSubscriptionRevisions: true, supportsUnavailable, keepAliveIntervalMs: 0,
    });
    const unavailable = (revision: number) => context.simulateMessage({ type: 'Unavailable', queryId: 'first', revision });

    beforeEach(() => {
        context.setup();
        clock = sinon.useFakeTimers();
        sinon.stub(Math, 'random').returns(0.5);
        openStream = sinon.spy(globalThis, 'EventSource');
        callback = sinon.stub();
        context.connection = new ServerSentEventHubConnection('http://localhost/hub?existing=1', '/subscribe', '/unsubscribe', '', undefined, undefined, context.policy);
        context.connection.subscribe('first', request, callback);
        context.simulateOpen();
    });

    afterEach(() => {
        context.connection.dispose();
        clock.restore();
        sinon.restore();
    });

    it('preserves the subscription, grows the jitter window and resets it only on data', () => {
        connected('connection', true);
        const url = new URL(openStream.firstCall.args[0]);
        expect(url.searchParams.get('existing')).toBe('1');
        expect(url.searchParams.get('supportsUnavailable')).toBe('true');
        context.connection.subscribe('sibling', request, sinon.stub());
        const first = subscribes()[0];
        unavailable(first.revision);
        unavailable(first.revision);
        clock.tick(1499);
        expect(subscribes()).toHaveLength(2);
        expect(callback.callCount).toBe(0);
        clock.tick(1);
        expect(subscribes().map(message => message.queryId)).toEqual(['first', 'sibling', 'first']);
        const retry = subscribes()[2];
        expect(retry.request).toEqual(request);
        expect(retry.revision).toBeGreaterThan(first.revision);
        unavailable(first.revision);
        unavailable(retry.revision);
        clock.tick(2499);
        expect(subscribes()).toHaveLength(3);
        clock.tick(1);
        const { revision } = subscribes()[3];
        context.simulateMessage({ type: 'QueryResult', queryId: 'first', revision, payload: { data: ['allowed'] } });
        expect(callback.args).toEqual([[{ data: ['allowed'] }]]);
        unavailable(revision);
        clock.tick(1500);
        expect(subscribes()).toHaveLength(5);
    });

    it('ignores Unavailable from a server without the capability echo', () => {
        connected();
        const { revision } = subscribes()[0];
        unavailable(revision);
        clock.tick(3000);
        expect(subscribes()).toHaveLength(1);
        context.simulateMessage({ type: 'QueryResult', queryId: 'first', revision, payload: { data: ['allowed'] } });
        expect(callback.callCount).toBe(1);
    });

    it('defers replay to the pending retry on the new connection', () => {
        connected('connection', true);
        const { revision } = subscribes()[0];
        unavailable(revision);
        context.simulateError();
        context.policy.schedule.lastCall.args[0]();
        context.simulateOpen();
        connected('new-connection', true);
        expect(subscribes()).toHaveLength(1);
        clock.tick(1500);
        expect(subscribes()).toHaveLength(2);
        expect(subscribes()[1].connectionId).toBe('new-connection');
        expect(subscribes()[1].revision).toBeGreaterThan(revision);
    });

    it('caps the backoff while preserving jitter after repeated unavailable checks', () => {
        connected('connection', true);
        for (const [index, delay] of [1500, 2500, 4500, 8500, 15500, 15500].entries()) {
            unavailable(subscribes()[index].revision);
            clock.tick(delay - 1);
            expect(subscribes()).toHaveLength(index + 1);
            clock.tick(1);
            expect(subscribes()).toHaveLength(index + 2);
        }
        expect(callback.callCount).toBe(0);
    });

    it('ignores a failed POST completion from the previous revision', async () => {
        let failFirst: (response: Response) => void = () => { throw new Error('Expected a POST'); };
        context.fetchStub.onFirstCall().returns(new Promise<Response>(resolve => { failFirst = resolve; }));
        connected('connection', true);
        unavailable(subscribes()[0].revision);
        await clock.tickAsync(1500);
        failFirst(new Response(undefined, { status: 500 }));
        await clock.tickAsync(30000);
        expect(subscribes()).toHaveLength(2);
        expect(context.policy.schedule.callCount).toBe(0);
    });

    for (const action of ['unsubscribe', 'replace', 'dispose']) {
        it(`does not resurrect an abandoned attempt on ${action}`, () => {
            connected('connection', true);
            unavailable(subscribes()[0].revision);
            switch (action) {
                case 'unsubscribe': context.connection.unsubscribe('first'); break;
                case 'replace': context.connection.subscribe('first', request, sinon.stub()); break;
                case 'dispose': context.connection.dispose(); break;
            }
            clock.tick(3000);
            expect(subscribes()).toHaveLength(action === 'replace' ? 2 : 1);
        });
    }
}));
