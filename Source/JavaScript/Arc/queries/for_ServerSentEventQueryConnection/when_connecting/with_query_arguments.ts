// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { ServerSentEventQueryConnection } from '../../ServerSentEventQueryConnection.js';
import { QueryResult } from '../../QueryResult.js';

interface FakeEventSource {
    url: string;
    onmessage: ((event: MessageEvent) => void) | null;
    onerror: (() => void) | null;
    close: sinon.SinonStub;
}

describe('when connecting with query arguments', () => {
    let fakeEventSource: FakeEventSource;
    let connection: ServerSentEventQueryConnection<string[]>;
    let receivedData: QueryResult<string[]>[];

    beforeEach(() => {
        fakeEventSource = {
            url: '',
            onmessage: null,
            onerror: null,
            close: sinon.stub(),
        };

        const FakeEventSourceClass = function (this: FakeEventSource, url: string) {
            fakeEventSource.url = url;
            Object.assign(fakeEventSource, { onmessage: null, onerror: null });
            return fakeEventSource;
        };

        (globalThis as Record<string, unknown>)['EventSource'] = FakeEventSourceClass;

        receivedData = [];
        connection = new ServerSentEventQueryConnection<string[]>(
            new URL('http://localhost/.cratis/queries/sse?query=Test')
        );
        connection.connect(
            (result: QueryResult<string[]>) => receivedData.push(result),
            { category: 'books', date: new Date('2026-12-31T15:00:00+01:00') }
        );
    });

    afterEach(() => {
        delete (globalThis as Record<string, unknown>)['EventSource'];
        sinon.restore();
    });

    it('should append query arguments to the URL', () => fakeEventSource.url.should.contain('category=books'));
    it('should send a date argument as ISO 8601', () => new URL(fakeEventSource.url).searchParams.get('date')!.should.equal('2026-12-31T14:00:00.000Z'));

    describe('when a message arrives', () => {
        const result = { data: ['a', 'b'], isSuccess: true, isAuthorized: true, isValid: true, hasExceptions: false, hasData: true, validationResults: [], exceptionMessages: [], exceptionStackTrace: '', paging: { page: 0, size: 0, totalItems: 0, totalPages: 0 } };

        beforeEach(() => {
            fakeEventSource.onmessage!({ data: JSON.stringify(result) } as MessageEvent);
        });

        it('should deliver the payload to the callback', () => receivedData.length.should.equal(1));
        it('should pass through the raw QueryResult in direct mode', () => receivedData[0]!.isSuccess.should.be.true);
    });
});
