// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { a_stream_hub } from './given/a_stream_hub.js';
import { given } from '../../given.js';

describe('when queries have other headers', given(a_stream_hub, context => {
    beforeEach(() => {
        context.setup();
        context.hub.subscribe('ours', { queryName: 'Orders' }, sinon.stub(), () => ({ 'Tenant-ID': 'ours' }));
        context.hub.subscribe('also-ours', { queryName: 'Customers' }, sinon.stub(), () => ({ 'tenant-id': 'ours' }));
        context.hub.subscribe('theirs', { queryName: 'Orders' }, sinon.stub(), () => ({ 'Tenant-ID': 'theirs' }));
        context.gather();
    });

    afterEach(() => context.teardown());

    it('should open a stream for each set of headers', () => context.streams.length.should.equal(2));
    it('should carry the queries with the same headers on one stream', () => context.streams[0].queryIds.should.deep.equal(['ours', 'also-ours']));
    it('should send the headers of the queries with the stream', () => context.streams[1].headers['tenant-id'].should.equal('theirs'));
}));
