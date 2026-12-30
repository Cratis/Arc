// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { a_descriptor } from '../given/a_descriptor.js';
import { given } from '../../../given.js';
import { Globals } from '../../../Globals.js';
import { QueryTransportMethod } from '../../QueryTransportMethod.js';
import { createObservableQueryConnection } from '../../ObservableQueryConnectionFactory.js';
import { SSE_HUB_ROUTE } from '../../ServerSentEventQueryConnection.js';
import { MultiplexedObservableQueryConnection, resetSharedMultiplexer } from '../../ObservableQueryMultiplexer.js';
import { IObservableQueryConnection } from '../../IObservableQueryConnection.js';
import { GATHER_MS } from '../../ServerSentEventStreamHub.js';

import * as sinon from 'sinon';

describe('when creating with hub mode and SSE transport', given(a_descriptor, context => {
    let connection: IObservableQueryConnection<unknown>;
    let fetchStub: sinon.SinonStub;
    let clock: sinon.SinonFakeTimers;

    beforeEach(() => {
        clock = sinon.useFakeTimers();
        Globals.queryDirectMode = false;
        Globals.queryTransportMethod = QueryTransportMethod.ServerSentEvents;
        fetchStub = sinon.stub().returns(new Promise(() => {}));
        (globalThis as Record<string, unknown>)['fetch'] = fetchStub;

        connection = createObservableQueryConnection(context.descriptor);
        (connection as MultiplexedObservableQueryConnection<unknown>).connect(sinon.stub());
        clock.tick(GATHER_MS);
    });

    afterEach(() => {
        Globals.queryDirectMode = context.originalDirectMode;
        Globals.queryTransportMethod = context.originalTransportMethod;
        delete (globalThis as Record<string, unknown>)['fetch'];
        resetSharedMultiplexer();
        clock.restore();
    });

    it('should return a MultiplexedObservableQueryConnection', () => connection.should.be.instanceOf(MultiplexedObservableQueryConnection));
    it('should open one stream', () => fetchStub.calledOnce.should.be.true);
    it('should open it with a POST', () => fetchStub.firstCall.args[1].method.should.equal('POST'));
    it('should send one JSON content type, which the server takes', () => (fetchStub.firstCall.args[1].headers as Headers).get('Content-Type')!.should.equal('application/json'));
    it('should target the SSE demultiplexer endpoint', () => (fetchStub.firstCall.args[0] as string).should.include(SSE_HUB_ROUTE));
    it('should carry the query in the body', () => JSON.parse(fetchStub.firstCall.args[1].body).subscriptions[0].request.queryName.should.equal(context.descriptor.queryName));
    it('should not include the per-query route', () => (fetchStub.firstCall.args[0] as string).should.not.include('/api/test/item-42'));
}));
