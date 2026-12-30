// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub, type OpenedStream } from './given/a_stream_hub.js';
import { given } from '../../given.js';

describe('when a query is added', given(a_stream_hub, context => {
    let orders: sinon.SinonStub;
    let first: OpenedStream;
    let second: OpenedStream;

    beforeEach(() => {
        context.setup();
        orders = sinon.stub();
        context.hub.subscribe('orders', { queryName: 'Orders' }, orders);
        context.gather();
        first = context.latest;
        first.connect();
        first.result('orders', ['first']);

        context.hub.subscribe('customers', { queryName: 'Customers' }, sinon.stub());
        context.gather();
        second = context.latest;
    });

    afterEach(() => context.teardown());

    it('should open a new stream with every query', () => second.queryIds.should.deep.equal(['orders', 'customers']));
    it('should keep the query that was there at its revision', () => second.revisionOf('orders').should.equal(first.revisionOf('orders')));
    it('should keep the old stream until the new one is connected', () => first.close.called.should.be.false);

    describe('and the old stream sends a result before the new one is connected', () => {
        beforeEach(() => first.result('orders', ['second']));

        it('should deliver it', () => orders.lastCall.args[0].data.should.deep.equal(['second']));
    });

    describe('and the new stream is connected', () => {
        beforeEach(() => {
            second.connect();
            first.result('orders', ['stale']);
        });

        it('should close the old stream', () => first.close.calledOnce.should.be.true);
        it('should not deliver what the old stream sends afterwards', () => orders.callCount.should.equal(1));
    });

    describe('and another query is added before the new stream is connected', () => {
        beforeEach(() => {
            context.hub.subscribe('products', { queryName: 'Products' }, sinon.stub());
            context.gather();
        });

        it('should close the replacement that never connected', () => second.close.calledOnce.should.be.true);
        it('should keep the old stream delivering', () => first.close.called.should.be.false);
        it('should open a stream with every query', () => context.latest.queryIds.should.deep.equal(['orders', 'customers', 'products']));
    });
}));
