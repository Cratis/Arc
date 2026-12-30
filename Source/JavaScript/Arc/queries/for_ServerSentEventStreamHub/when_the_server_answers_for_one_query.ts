// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub, type OpenedStream } from './given/a_stream_hub.js';
import { given } from '../../given.js';
import { HubMessageType } from '../WebSocketHubConnection.js';

describe('when the server answers for one query', given(a_stream_hub, context => {
    let orders: sinon.SinonStub;
    let stream: OpenedStream;

    beforeEach(() => {
        context.setup();
        orders = sinon.stub();
        context.hub.subscribe('orders', { queryName: 'Orders' }, orders);
        context.hub.subscribe('customers', { queryName: 'Customers' }, sinon.stub());
        context.gather();
        stream = context.latest;
        stream.connect();
    });

    afterEach(() => context.teardown());

    describe('that it is not authorized', () => {
        beforeEach(() => {
            stream.send({ type: HubMessageType.Unauthorized, queryId: 'orders', revision: stream.revisionOf('orders') });
            context.hub.subscribe('products', { queryName: 'Products' }, sinon.stub());
            context.gather();
        });

        it('should tell the query', () => orders.firstCall.args[0].isAuthorized.should.be.false);
        it('should leave it out of the next stream', () => context.latest.queryIds.should.deep.equal(['customers', 'products']));
    });

    describe('that it is unavailable for now', () => {
        let revision: number;

        beforeEach(() => {
            revision = stream.revisionOf('orders');
            stream.send({ type: HubMessageType.Unavailable, queryId: 'orders', revision, payload: { retryAfterMs: 1000 } });
            context.clock.tick(31000);
        });

        it('should open a stream that asks for it again', () => context.latest.queryIds.should.contain('orders'));
        it('should ask for it with a new revision', () => context.latest.revisionOf('orders').should.be.greaterThan(revision));
    });

    describe('with a revision it did not ask for', () => {
        beforeEach(() => stream.send({ type: HubMessageType.QueryResult, queryId: 'orders', revision: 99, payload: { isSuccess: true, data: [] } }));

        it('should not deliver it', () => orders.called.should.be.false);
    });
}));
