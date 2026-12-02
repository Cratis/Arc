// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { CommandResult, getCommandExecutionState } from '../../index.js';
import { a_command } from '../given/a_command.js';

describe('when validating a command while validation is pending', given(a_command, context => {
    let whileValidationIsPending: boolean;

    beforeEach(async () => {
        const request = Promise.withResolvers<Response>();
        context.fetchHelper.stubFetch().returns(request.promise);
        const validation = context.command.validate();
        whileValidationIsPending = getCommandExecutionState(context.command).isExecuting;
        request.resolve(Response.json({ ...CommandResult.empty, correlationId: CommandResult.empty.correlationId.toString() }));
        await validation;
    });

    afterEach(() => context.fetchStub.restore());

    it('should not report an execution in progress', () => whileValidationIsPending.should.be.false);
}));
