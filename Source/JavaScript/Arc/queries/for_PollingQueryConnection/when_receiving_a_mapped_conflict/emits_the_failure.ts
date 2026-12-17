// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { a_polling_query_connection } from '../given/a_polling_query_connection.js';

describe('when receiving a mapped conflict', given(a_polling_query_connection, context => {
    const feedback = { messageId: 'orders.already-closed', messageArguments: { order: 42 } };

    beforeEach(async () => {
        context.respond(409, {}, {
            data: null, isSuccess: false, hasExceptions: true,
            exceptionMessages: ['Order is already closed'], errorCode: 'order-closed', feedback
        });
        context.connection.connect(context.dataReceived);
        await context.clock.tickAsync(0);
    });

    it('should deliver the failure', () => context.dataReceived.firstCall.args[0].isSuccess.should.be.false);
    it('should deliver the error code', () => context.dataReceived.firstCall.args[0].errorCode.should.equal('order-closed'));
    it('should deliver the feedback', () => context.dataReceived.firstCall.args[0].feedback.should.deep.equal(feedback));
}));
