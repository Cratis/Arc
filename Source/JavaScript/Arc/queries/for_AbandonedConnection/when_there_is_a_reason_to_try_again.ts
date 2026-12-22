// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { an_abandoned_hub_connection, transports } from './given/an_abandoned_hub_connection.js';

const reasons: [string, (context: an_abandoned_hub_connection) => void][] = [
    ['the browser comes online', (_) => _.window.dispatchEvent(new Event('online'))],
    ['the page becomes visible', (_) => _.document.dispatchEvent(new Event('visibilitychange'))],
    ['another query subscribes', (_) => _.hub.connection.subscribe('q2', { queryName: 'Other' }, () => undefined)],
];

for (const [transport, createHub] of transports) describe(`when there is a reason to try an abandoned ${transport} hub connection again`, () => {
    let context: an_abandoned_hub_connection;
    let openedBefore: number;

    beforeEach(() => {
        context = new an_abandoned_hub_connection(createHub);
        context.abandon();
        context.hub.policy.schedule.returns(true);
        context.hub.policy.reset.resetHistory();
        openedBefore = context.hub.openedConnections();
    });

    afterEach(() => context.dispose());

    for (const [reason, trigger] of reasons) describe(`because ${reason}`, () => {
        beforeEach(() => trigger(context));

        it('should open one new connection', () => context.hub.openedConnections().should.equal(openedBefore + 1));
        it('should start the reconnect policy over', () => context.hub.policy.reset.calledOnce.should.be.true);
        it('should deliver results again', () => {
            context.hub.announce();
            context.hub.push({ isSuccess: true, data: ['fresh'] });
            context.results.at(-1)!.isSuccess.should.be.true;
        });
        it('should not open yet another connection on the next sign', () => {
            context.window.dispatchEvent(new Event('online'));
            context.hub.openedConnections().should.equal(openedBefore + 1);
        });
    });

    it('should not try again when the page is hidden', () => {
        context.document.visibilityState = 'hidden';
        context.document.dispatchEvent(new Event('visibilitychange'));
        context.hub.openedConnections().should.equal(openedBefore);
    });

    it('should not try again once the last query has unsubscribed', () => {
        context.hub.connection.unsubscribe('q1');
        context.window.dispatchEvent(new Event('online'));
        context.hub.openedConnections().should.equal(openedBefore);
    });

    describe('because the hub connection is used again after its last query unsubscribed', () => {
        beforeEach(() => {
            context.hub.connection.unsubscribe('q1');
            context.hub.connection.subscribe('q2', { queryName: 'Other' }, () => undefined);
        });

        it('should open one new connection', () => context.hub.openedConnections().should.equal(openedBefore + 1));
        it('should start the reconnect policy over', () => context.hub.policy.reset.calledOnce.should.be.true);
    });
});
