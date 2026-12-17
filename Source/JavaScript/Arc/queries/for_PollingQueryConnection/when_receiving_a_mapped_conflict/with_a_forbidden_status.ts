// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { a_polling_query_connection } from '../given/a_polling_query_connection.js';

describe('when receiving a mapped failure with a forbidden status', given(a_polling_query_connection, context => {
    beforeEach(async () => {
        context.respond(403, {}, {
            data: null, isSuccess: false, hasExceptions: true,
            exceptionMessages: ['Order is locked'], errorCode: 'order-locked'
        });
        context.connection.connect(context.dataReceived);
        await context.clock.tickAsync(60000);
    });

    it('should deliver the failure as authorized', () => context.dataReceived.firstCall.args[0].isAuthorized.should.be.true);
    it('should deliver the error code', () => context.dataReceived.firstCall.args[0].errorCode.should.equal('order-locked'));
    it('should keep polling', () => context.fetchStub.callCount.should.be.greaterThan(1));
}));
