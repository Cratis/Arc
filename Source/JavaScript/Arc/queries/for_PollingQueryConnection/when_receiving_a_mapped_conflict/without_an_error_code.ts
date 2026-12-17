// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { a_polling_query_connection } from '../given/a_polling_query_connection.js';

describe('when receiving a conflict without an error code', given(a_polling_query_connection, context => {
    beforeEach(async () => {
        context.respond(409, {}, { data: null, isSuccess: false, hasExceptions: true });
        context.connection.connect(context.dataReceived);
        await context.clock.tickAsync(0);
    });

    it('should not deliver the untyped failure', () => context.dataReceived.called.should.be.false);
}));
