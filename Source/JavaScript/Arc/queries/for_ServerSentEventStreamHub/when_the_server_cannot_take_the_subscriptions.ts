// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub } from './given/a_stream_hub.js';
import { given } from '../../given.js';

describe('when the server cannot take the subscriptions', given(a_stream_hub, context => {
    let orders: sinon.SinonStub;

    beforeEach(() => {
        context.setup();
        orders = sinon.stub();
        context.hub.subscribe('orders', { queryName: 'Orders' }, orders);
        context.gather();
        context.latest.fail(405);
    });

    afterEach(() => context.teardown());

    it('should subscribe the query on the shared stream', () => context.fallback.subscribe.calledOnceWith('orders', { queryName: 'Orders' }, orders).should.be.true);
    it('should not try the stream again', () => context.policy.schedule.called.should.be.false);

    describe('and a query subscribes afterwards', () => {
        beforeEach(() => context.hub.subscribe('customers', { queryName: 'Customers' }, sinon.stub()));

        it('should subscribe it on the shared stream', () => context.fallback.subscribe.calledWith('customers').should.be.true);
    });

    describe('and another hub for the same server subscribes', () => {
        let streams: number;

        beforeEach(() => {
            streams = context.streams.length;
            context.createHub().subscribe('products', { queryName: 'Products' }, sinon.stub());
            context.gather();
        });

        it('should go straight to the shared stream', () => context.fallback.subscribe.calledWith('products').should.be.true);
        it('should open no stream', () => context.streams.length.should.equal(streams));
    });
}));
