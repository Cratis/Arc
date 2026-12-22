// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import type { ObservableQueryRequestOptions } from '../../RequestDefaults.js';
import { ServerSentEventQueryConnection } from '../ServerSentEventQueryConnection.js';

describe('when the stream fails and the browser retries', () => {
    const CONNECTING = 0;
    let policy: { attempt: number; schedule: sinon.SinonStub; reset: sinon.SinonStub; cancel: sinon.SinonStub };
    let eventSource: { readyState: number; close: sinon.SinonStub; onopen?: () => void; onerror?: () => void };
    let eventSourceFactory: sinon.SinonStub;

    beforeEach(() => {
        sinon.stub(console, 'warn');
        policy = { attempt: 0, schedule: sinon.stub().returns(true), reset: sinon.stub(), cancel: sinon.stub() };
        eventSource = { readyState: CONNECTING, close: sinon.stub() };
        eventSourceFactory = sinon.stub().returns(eventSource);
        const connection = new ServerSentEventQueryConnection<string[]>(
            new URL('http://localhost/api/queries/latest'), { eventSourceFactory } as unknown as ObservableQueryRequestOptions, policy);
        connection.connect(() => undefined);
        eventSource.onerror!();
    });

    afterEach(() => sinon.restore());

    it('should leave reconnecting to the browser', () => policy.schedule.called.should.be.false);
    it('should not open another stream', () => eventSourceFactory.calledOnce.should.be.true);
    it('should start the reconnect policy over once the stream opens', () => {
        eventSource.onopen!();
        policy.reset.calledOnce.should.be.true;
    });
});
