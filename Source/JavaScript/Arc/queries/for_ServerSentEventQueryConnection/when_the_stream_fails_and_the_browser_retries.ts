// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import type { ObservableQueryRequestOptions } from '../../RequestDefaults.js';
import { ServerSentEventQueryConnection } from '../ServerSentEventQueryConnection.js';

describe('when the stream fails and the browser retries', () => {
    const CONNECTING = 0;
    let policy: { attempt: number; schedule: sinon.SinonStub; reset: sinon.SinonStub; cancel: sinon.SinonStub };
    let eventSource: { readyState: number; close: sinon.SinonStub; onopen?: () => void; onmessage?: (event: { data: string }) => void; onerror?: () => void };
    let eventSourceFactory: sinon.SinonStub;
    let connection: ServerSentEventQueryConnection<string[]>;

    beforeEach(() => {
        sinon.stub(console, 'warn');
        policy = { attempt: 0, schedule: sinon.stub().returns(true), reset: sinon.stub(), cancel: sinon.stub() };
        eventSource = { readyState: CONNECTING, close: sinon.stub() };
        eventSourceFactory = sinon.stub().returns(eventSource);
        connection = new ServerSentEventQueryConnection<string[]>(
            new URL('http://localhost/api/queries/latest'), { eventSourceFactory } as unknown as ObservableQueryRequestOptions, policy);
        connection.connect(() => undefined);
        eventSource.onerror!();
    });

    afterEach(() => sinon.restore());

    it('should leave reconnecting to the browser', () => policy.schedule.called.should.be.false);
    it('should not open another stream', () => eventSourceFactory.calledOnce.should.be.true);

    describe('and the stream opens and ends without a successful result', () => {
        beforeEach(() => {
            eventSource.onopen!();
            eventSource.onmessage!({ data: JSON.stringify({ isSuccess: false, hasExceptions: true }) });
            eventSource.onerror!();
        });

        it('should stop the browser from retrying', () => eventSource.close.calledOnce.should.be.true);
        it('should leave reconnecting to the reconnect policy', () => policy.schedule.calledOnce.should.be.true);
    });

    describe('and closing a stream that opened in vain disconnects the query', () => {
        beforeEach(() => {
            eventSource.close.callsFake(() => connection.disconnect());
            eventSource.onopen!();
            eventSource.onerror!();
        });

        it('should not reconnect', () => policy.schedule.called.should.be.false);
    });

    describe('and the stream opens and ends after a successful result', () => {
        beforeEach(() => {
            eventSource.onopen!();
            eventSource.onmessage!({ data: JSON.stringify({ isSuccess: true, data: [] }) });
            eventSource.onerror!();
        });

        it('should start the reconnect policy over', () => policy.reset.calledOnce.should.be.true);
        it('should leave reconnecting to the browser', () => policy.schedule.called.should.be.false);
    });
});
