// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub, type OpenedStream } from './given/a_stream_hub.js';
import { given } from '../../given.js';
import { observableQueryConnectionAbandoned } from '../observableQueryConnectionAbandoned.js';

describe('when the stream fails', given(a_stream_hub, context => {
    let orders: sinon.SinonStub;
    let first: OpenedStream;

    beforeEach(() => {
        context.setup();
        orders = sinon.stub();
        context.hub.subscribe('orders', { queryName: 'Orders' }, orders);
        context.gather();
        first = context.latest;
        first.connect();
    });

    afterEach(() => context.teardown());

    describe('because it was lost', () => {
        beforeEach(() => {
            first.fail();
            context.policy.schedule.firstCall.args[0]();
        });

        it('should open it again through the reconnect policy', () => context.streams.length.should.equal(2));
        it('should carry the query again', () => context.latest.queryIds.should.deep.equal(['orders']));
    });

    describe('because the caller was refused', () => {
        beforeEach(() => first.fail(401));

        it('should tell the query it is not authorized', () => orders.firstCall.args[0].isAuthorized.should.be.false);
        it('should not open it again', () => context.policy.schedule.called.should.be.false);
    });

    describe('and the reconnect policy gives up', () => {
        beforeEach(() => {
            context.policy.schedule.returns(false);
            first.fail(503);
        });

        it('should tell the query the connection was abandoned', () => orders.firstCall.args[0].errorCode.should.equal(observableQueryConnectionAbandoned));
    });

    describe('while its replacement is not yet connected', () => {
        let second: OpenedStream;

        beforeEach(() => {
            context.hub.subscribe('customers', { queryName: 'Customers' }, sinon.stub());
            context.gather();
            second = context.latest;
            second.fail(502);
            first.result('orders', ['still here']);
        });

        it('should keep the old stream delivering', () => orders.lastCall.args[0].data.should.deep.equal(['still here']));
        it('should open the replacement again through the reconnect policy', () => context.policy.schedule.calledOnce.should.be.true);

        describe('and the reconnect policy opens it again', () => {
            beforeEach(() => context.policy.schedule.firstCall.args[0]());

            it('should open a stream with every query', () => context.latest.queryIds.should.deep.equal(['orders', 'customers']));
            it('should keep the old stream until the new one is connected', () => first.close.called.should.be.false);
        });
    });
}));
