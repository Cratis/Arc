// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { a_polling_query_connection } from '../given/a_polling_query_connection.js';

describe('when polling returns a retryable 503', given(a_polling_query_connection, context => {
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
