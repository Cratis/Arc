// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { a_hub_connection_in_a_page } from './given/a_hub_connection_in_a_page.js';

describe('when the page enters the back/forward cache', () => {
    let context: a_hub_connection_in_a_page;

    beforeEach(() => {
        context = new a_hub_connection_in_a_page();
    });

    afterEach(() => context.dispose());

    describe('and it has not been left yet', () => {
        beforeEach(() => context.goBack());

        it('should keep the connection it has', () => context.eventSources.length.should.equal(1));
        it('should not close it', () => context.eventSources[0].close.called.should.be.false);
    });

    describe('and it stays there', () => {
        beforeEach(() => context.leave());

        it('should close the connection', () => context.eventSources[0].close.calledOnce.should.be.true);
        it('should keep the subscriptions', () => context.connection.queryCount.should.equal(2));
        it('should not schedule a reconnect', () => context.policy.schedule.called.should.be.false);
        it('should not deliver a result', () => context.results.should.be.empty);
    });

    describe('and a query subscribes before the page is frozen', () => {
        beforeEach(() => {
            context.leave();
            context.connection.subscribe('q3', { queryName: 'Third' }, () => undefined);
        });

        it('should not open a connection', () => context.eventSources.length.should.equal(1));
        it('should subscribe it when the user goes back', () => {
            context.goBack();
            context.connect('second');
            context.subscribedOn('second').should.deep.equal(['q1', 'q2', 'q3']);
        });
    });

    describe('and the user goes back', () => {
        beforeEach(() => {
            context.leave();
            context.goBack();
            context.connect('second');
        });

        it('should open one new connection', () => context.eventSources.length.should.equal(2));
        it('should restore the subscriptions', () => context.subscribedOn('second').should.deep.equal(['q1', 'q2']));
        it('should deliver results again', () => {
            context.simulateMessage({ type: 'QueryResult', queryId: 'q1', payload: { isSuccess: true, data: ['fresh'] } });
            context.results.length.should.equal(1);
        });
        it('should close the new connection when the page is left again', () => {
            context.leave();
            context.eventSources[1].close.calledOnce.should.be.true;
        });
    });

    describe('and a reconnect was waiting', () => {
        beforeEach(() => {
            context.simulateError();
            context.policy.cancel.resetHistory();
            context.leave();
        });

        it('should cancel the reconnect', () => context.policy.cancel.called.should.be.true);
        it('should not open a connection if the reconnect still runs', () => {
            context.policy.schedule.firstCall.args[0]();
            context.eventSources.length.should.equal(1);
        });
    });

    describe('and every query unsubscribes before the user goes back', () => {
        beforeEach(() => {
            context.leave();
            context.connection.unsubscribe('q1');
            context.connection.unsubscribe('q2');
            context.goBack();
        });

        it('should not open a connection', () => context.eventSources.length.should.equal(1));
    });

    describe('and the connection is disposed before the user goes back', () => {
        beforeEach(() => {
            context.leave();
            context.connection.dispose();
            context.goBack();
        });

        it('should not open a connection', () => context.eventSources.length.should.equal(1));
    });
});
