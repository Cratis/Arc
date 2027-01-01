// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { ObservableQueryConnection } from '../ObservableQueryConnection.js';

describe('when connecting with query arguments', () => {
    let originalWebSocket: typeof WebSocket;
    let connection: ObservableQueryConnection<unknown>;
    let socketConstructor: sinon.SinonStub;

    beforeEach(() => {
        originalWebSocket = globalThis.WebSocket;
        socketConstructor = sinon.stub().returns({ close: sinon.stub() });
        globalThis.WebSocket = socketConstructor as unknown as typeof WebSocket;
        connection = new ObservableQueryConnection(new URL('https://example.com/api/test?existing=1'), '');
    });

    afterEach(() => {
        connection.disconnect();
        globalThis.WebSocket = originalWebSocket;
    });

    it('should send a date argument as ISO 8601', () => {
        connection.connect(() => {}, { date: new Date('2026-12-31T15:00:00+01:00') });

        new URL(socketConstructor.firstCall.args[0]).searchParams.get('date')!.should.equal('2026-12-31T14:00:00.000Z');
    });

    it('should send an array as comma-separated values and a dictionary as JSON', () => {
        connection.connect(() => {}, { dates: [new Date('2026-12-31T14:00:00Z'), new Date('2027-01-01T00:00:00Z')], parts: { comma: 'a,b' } });

        const sent = new URL(socketConstructor.firstCall.args[0]).searchParams;
        sent.get('dates')!.should.equal('2026-12-31T14:00:00.000Z,2027-01-01T00:00:00.000Z');
        sent.get('parts')!.should.equal('{"comma":"a,b"}');
    });

    it('should encode argument keys and values and omit nullish arguments', () => {
        connection.connect(() => {}, { 'tag&name=': 'a+b & #%=c', absent: undefined, empty: null });

        Object.fromEntries(new URL(socketConstructor.firstCall.args[0]).searchParams).should.deep.equal({ existing: '1', 'tag&name=': 'a+b & #%=c' });
    });
});
