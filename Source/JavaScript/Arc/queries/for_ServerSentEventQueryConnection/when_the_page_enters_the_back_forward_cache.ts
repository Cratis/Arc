// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type sinon from 'sinon';
import { a_direct_connection, transports } from '../for_AbandonedConnection/given/a_direct_connection.js';

const [, serverSentEvents] = transports.find(([name]) => name === 'SSE')!;

describe('when the page enters the back/forward cache', () => {
    let context: a_direct_connection;
    const leave = () => context.window.dispatchEvent(new Event('pagehide'));
    const goBack = () => context.window.dispatchEvent(new Event('pageshow'));

    beforeEach(() => {
        context = new a_direct_connection(serverSentEvents);
    });

    afterEach(() => context.dispose());

    describe('and it stays there', () => {
        beforeEach(() => leave());

        it('should close the stream', () => (context.opened[0].close as sinon.SinonStub).calledOnce.should.be.true);
        it('should not schedule a reconnect', () => context.policy.schedule.called.should.be.false);
        it('should not open a stream when the query connects again', () => {
            context.connection.connect(() => undefined);
            context.opened.length.should.equal(1);
        });
    });

    describe('and the user goes back', () => {
        beforeEach(() => {
            leave();
            goBack();
        });

        it('should open one new stream', () => context.opened.length.should.equal(2));
        it('should deliver results again', () => {
            context.opened[1].onmessage!({ data: JSON.stringify({ isSuccess: true, data: ['fresh'] }) });
            context.results.length.should.equal(1);
        });
    });

    describe('and the connection had been given up on', () => {
        beforeEach(() => {
            context.abandon();
            leave();
            context.document.dispatchEvent(new Event('visibilitychange'));
            goBack();
        });

        it('should open one new stream', () => context.opened.length.should.equal(2));
    });

    describe('and the query disconnects before the user goes back', () => {
        beforeEach(() => {
            leave();
            context.connection.disconnect();
            goBack();
        });

        it('should not open a stream', () => context.opened.length.should.equal(1));
    });

    describe('and the caller was no longer authorized', () => {
        beforeEach(() => {
            context.opened[0].onmessage!({ data: JSON.stringify({ isSuccess: false, isAuthorized: false }) });
            leave();
            goBack();
        });

        it('should not open a stream', () => context.opened.length.should.equal(1));
    });
});
