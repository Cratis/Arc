// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub } from './given/a_stream_hub.js';
import { given } from '../../given.js';

describe('when queries subscribe together', given(a_stream_hub, context => {
    let orders: sinon.SinonStub;
    let customers: sinon.SinonStub;
    let streamsBeforeGathering: number;

    beforeEach(() => {
        context.setup();
        orders = sinon.stub();
        customers = sinon.stub();
        context.hub.subscribe('orders', { queryName: 'Orders', arguments: { page: '1' } }, orders);
        context.hub.subscribe('customers', { queryName: 'Customers' }, customers);
        streamsBeforeGathering = context.streams.length;
        context.gather();
        context.latest.connect();
        context.latest.result('orders', ['an order']);
        context.latest.result('customers', ['a customer']);
    });

    afterEach(() => context.teardown());

    it('should open no stream before the changes are gathered', () => streamsBeforeGathering.should.equal(0));
    it('should open one stream', () => context.streams.length.should.equal(1));
    it('should post to the stream route', () => context.latest.url.should.contain('/.cratis/queries/sse?supportsUnavailable=true'));
    it('should carry both queries', () => context.latest.queryIds.should.deep.equal(['orders', 'customers']));
    it('should carry the request of each query', () => context.latest.body.subscriptions[0].request.should.deep.equal({ queryName: 'Orders', arguments: { page: '1' } }));
    it('should give each query its own revision', () => context.latest.revisionOf('orders').should.not.equal(context.latest.revisionOf('customers')));
    it('should deliver the result of the first query', () => orders.firstCall.args[0].data.should.deep.equal(['an order']));
    it('should deliver the result of the second query', () => customers.firstCall.args[0].data.should.deep.equal(['a customer']));
    it('should be connected', () => context.hub.isConnected.should.be.true);
}));
