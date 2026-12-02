// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { PollingQueryConnection } from '../../PollingQueryConnection.js';
import { a_polling_query_connection } from '../given/a_polling_query_connection.js';

describe('when polling returns a retryable 503 with Retry-After', given(a_polling_query_connection, context => {
    beforeEach(async () => {
        context.respond(503, { 'Retry-After': '3' }, { data: undefined, isSuccess: false, isRetryable: true });
        context.connection.connect(context.dataReceived);
        await context.clock.tickAsync(0);
    });

    for (const status of [200, 403]) {
        it(`waits for the hint plus jitter, then delivers the subsequent ${status}`, async () => {
            context.fetchStub.onSecondCall().resolves(new Response(JSON.stringify(context.envelope(
                status === 200 ? 'available' : undefined, { isAuthorized: status === 200 },
            )), { status }));
            await context.clock.tickAsync(3499);
            expect(context.fetchStub.callCount).toBe(1);
            expect(context.dataReceived.callCount).toBe(0);
            await context.clock.tickAsync(1);
            expect(context.fetchStub.callCount).toBe(2);
            expect(context.dataReceived.callCount).toBe(1);
            expect(context.dataReceived.firstCall.args[0].isAuthorized).toBe(status === 200);
        });
    }

    it('cancels the retry on disconnect', async () => {
        context.connection.disconnect();
        await context.clock.tickAsync(30000);
        expect(context.fetchStub.callCount).toBe(1);
        expect(context.dataReceived.callCount).toBe(0);
    });
}));

describe('when bounding the retry delay for a retryable 503 with Retry-After', given(a_polling_query_connection, context => {
    for (const [retryAfter, delay] of [['1', 4000], ['20', 8000]] as const) {
        it(`honors the configured interval bounds for a ${retryAfter}s hint`, async () => {
            context.connection = new PollingQueryConnection(new URL('https://example.com/api/items/42'), () => ({}), '', {
                intervalMs: 5000, minIntervalMs: 4000, maxIntervalMs: 8000, backoffMultiplier: 2, jitterRatio: 0.2,
            });
            context.respond(503, { 'Retry-After': retryAfter }, { data: undefined, isSuccess: false, isRetryable: true });
            context.connection.connect(context.dataReceived);
            await context.clock.tickAsync(delay - 1);
            expect(context.fetchStub.callCount).toBe(1);
            expect(context.dataReceived.callCount).toBe(0);
            await context.clock.tickAsync(1);
            expect(context.fetchStub.callCount).toBe(2);
        });
    }
}));

describe('when polling returns a retryable 503 without Retry-After', given(a_polling_query_connection, context => {
    it('delivers the error envelope and retries on the existing failure schedule', async () => {
        context.respond(503, {}, {
            data: undefined, isSuccess: false, isRetryable: true, hasExceptions: true, exceptionMessages: ['Query failed'],
        });
        context.connection.connect(context.dataReceived);
        await context.clock.tickAsync(0);
        expect(context.dataReceived.callCount).toBe(1);
        expect(context.dataReceived.firstCall.args[0]).toMatchObject({
            isSuccess: false, isRetryable: true, hasExceptions: true, exceptionMessages: ['Query failed'],
        });
        await context.clock.tickAsync(1999);
        expect(context.fetchStub.callCount).toBe(1);
        await context.clock.tickAsync(1);
        expect(context.fetchStub.callCount).toBe(2);
    });
}));
