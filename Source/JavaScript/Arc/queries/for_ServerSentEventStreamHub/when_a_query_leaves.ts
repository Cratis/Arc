// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub, type OpenedStream } from './given/a_stream_hub.js';
import { given } from '../../given.js';

describe('when a query leaves', given(a_stream_hub, context => {
    let first: OpenedStream;

    beforeEach(() => {
        context.setup();
        context.hub.subscribe('orders', { queryName: 'Orders' }, sinon.stub());
        context.hub.subscribe('customers', { queryName: 'Customers' }, sinon.stub());
        context.gather();
        first = context.latest;
        first.connect();
        context.hub.unsubscribe('customers');
        context.gather();
    });

    afterEach(() => context.teardown());

    it('should open a stream without it', () => context.latest.queryIds.should.deep.equal(['orders']));

    describe('and the last query leaves', () => {
        let streams: number;

        beforeEach(() => {
            context.hub.unsubscribe('orders');
            streams = context.streams.length;
            context.gather();
        });

        it('should close every stream', () => context.streams.every(stream => stream.close.called).should.be.true);
        it('should open no other stream', () => context.streams.length.should.equal(streams));
    });
}));
