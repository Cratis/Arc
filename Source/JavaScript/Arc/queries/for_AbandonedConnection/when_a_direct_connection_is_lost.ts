// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type sinon from 'sinon';
import { observableQueryConnectionAbandoned } from '../observableQueryConnectionAbandoned.js';
import { a_direct_connection, transports } from './given/a_direct_connection.js';

for (const [name, transport] of transports) describe(`when a direct ${name} connection is lost`, () => {
    let context: a_direct_connection;

    beforeEach(() => {
        context = new a_direct_connection(transport);
    });

    afterEach(() => context.dispose());

    describe('and the reconnect policy schedules another attempt', () => {
        beforeEach(() => context.lose());

        it('should use one attempt', () => context.policy.schedule.calledOnce.should.be.true);
        it('should not deliver a result', () => context.results.should.be.empty);
        it('should open a new connection when the attempt is due', () => {
            context.policy.schedule.firstCall.args[0]();
            context.opened.length.should.equal(2);
        });
        it('should not try early when the browser comes online', () => {
            context.window.dispatchEvent(new Event('online'));
            context.opened.length.should.equal(1);
        });
    });

    describe('and the reconnect policy gives up', () => {
        beforeEach(() => context.abandon());

        it('should deliver one result', () => context.results.length.should.equal(1));
        it('should deliver it as failed', () => context.results[0].isSuccess.should.be.false);
        it('should deliver it as retryable', () => context.results[0].isRetryable!.should.be.true);
        it('should tell why', () => context.results[0].errorCode!.should.equal(observableQueryConnectionAbandoned));
    });

    const reasons: [string, () => void][] = [
        ['the browser comes online', () => context.window.dispatchEvent(new Event('online'))],
        ['the page becomes visible', () => context.document.dispatchEvent(new Event('visibilitychange'))],
    ];

    for (const [reason, trigger] of reasons) describe(`and given up on before ${reason}`, () => {
        beforeEach(() => {
            context.abandon();
            context.policy.reset.resetHistory();
            trigger();
        });

        it('should open one new connection', () => context.opened.length.should.equal(2));
        it('should start the reconnect policy over', () => context.policy.reset.calledOnce.should.be.true);
        it('should deliver results again', () => {
            context.opened.at(-1)!.onmessage!({ data: JSON.stringify({ isSuccess: true, data: ['fresh'] }) });
            context.results.at(-1)!.isSuccess.should.be.true;
        });
        it('should not open yet another connection on the next sign', () => {
            context.window.dispatchEvent(new Event('online'));
            context.opened.length.should.equal(2);
        });
    });

    describe('and given up on before the query disconnects', () => {
        beforeEach(() => {
            context.abandon();
            context.connection.disconnect();
            context.window.dispatchEvent(new Event('online'));
        });

        it('should not try again', () => context.opened.length.should.equal(1));
    });

    describe('and the query disconnects when it receives the failed result', () => {
        beforeEach(() => {
            context.onResult = () => context.connection.disconnect();
            context.abandon();
            context.window.dispatchEvent(new Event('online'));
        });

        it('should not try again', () => context.opened.length.should.equal(1));
    });

    describe('and the lost connection delivers a late message', () => {
        beforeEach(() => {
            context.abandon();
            context.opened[0].onmessage!({ data: JSON.stringify({ isSuccess: false, isAuthorized: false }) });
        });

        it('should ignore the message', () => context.results.length.should.equal(1));
    });

    describe('and the query connects again while an attempt is waiting', () => {
        beforeEach(() => {
            context.lose();
            context.policy.cancel.resetHistory();
            context.connection.connect(() => undefined);
        });

        it('should cancel the waiting attempt', () => context.policy.cancel.called.should.be.true);
        it('should open one new connection', () => context.opened.length.should.equal(2));
    });

    describe('and the query connects again when it receives the failed result', () => {
        beforeEach(() => {
            context.onResult = () => context.connection.connect(() => undefined);
            context.abandon();
            context.window.dispatchEvent(new Event('online'));
        });

        it('should open one new connection', () => context.opened.length.should.equal(2));
    });

    describe('and the query connects again while it is still connected', () => {
        beforeEach(() => {
            context.connection.connect(() => undefined);
            context.opened[0].onclose?.();
            context.opened[0].onerror?.();
        });

        it('should close the first connection', () => (context.opened[0].close as sinon.SinonStub).calledOnce.should.be.true);
        it('should not reconnect the first connection', () => context.policy.schedule.called.should.be.false);
    });

    describe('and closing the first connection disconnects the query', () => {
        beforeEach(() => {
            (context.opened[0].close as sinon.SinonStub).callsFake(() => context.connection.disconnect());
            context.connection.connect(() => undefined);
        });

        it('should not open another connection', () => context.opened.length.should.equal(1));
    });
});
