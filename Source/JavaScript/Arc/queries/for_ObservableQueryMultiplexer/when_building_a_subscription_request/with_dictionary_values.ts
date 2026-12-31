// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { describe, it } from 'vitest';
import { ObservableQueryMultiplexer } from '../../ObservableQueryMultiplexer.js';
import { SubscriptionRequest } from '../../WebSocketHubConnection.js';

const parts = { quoted: '"abc"', number: '42', comma: 'a,b' };

describe('when building a subscription request with dictionary values', () => {
    it('should send dictionary and date arguments as JSON and ISO 8601', () => {
        let received: SubscriptionRequest | undefined;
        const multiplexer = new ObservableQueryMultiplexer(1, () => ({
            queryCount: 0, lastPingLatency: 0, averageLatency: 0, isConnected: false,
            subscribe: (_id, request) => { received = request; },
            unsubscribe: () => {}, dispose: () => {}
        }));
        const date = new Date('2026-10-24T10:00:00Z');
        const dates = [date, new Date('2026-10-25T15:00:00+01:00')];
        const unsubscribe = multiplexer.subscribe('Parts.Get', { parts, count: 42, names: ['a', 'b'], date, dates }, () => {});
        received!.arguments!.parts!.should.equal(JSON.stringify(parts));
        received!.arguments!.count!.should.equal('42');
        received!.arguments!.names!.should.equal('a,b');
        received!.arguments!.date!.should.equal('2026-10-24T10:00:00.000Z');
        received!.arguments!.dates!.should.equal('2026-10-24T10:00:00.000Z,2026-10-25T14:00:00.000Z');
        unsubscribe();
        multiplexer.dispose();
    });
});
