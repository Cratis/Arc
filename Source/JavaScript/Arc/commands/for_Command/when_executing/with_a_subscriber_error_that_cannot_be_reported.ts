// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { getCommandExecutionState, subscribeToCommandExecutionState } from '../../index.js';
import { CommandResult } from '../../CommandResult.js';
import { a_command } from '../given/a_command.js';

describe('when executing with a subscriber error that cannot be reported', given(a_command, context => {
    const responseData = {
        correlationId: '12345678-1234-1234-1234-123456789012',
        isSuccess: true,
        isAuthorized: true,
        isValid: true,
        hasExceptions: false,
        validationResults: [],
        exceptionMessages: [],
        exceptionStackTrace: '',
        response: { data: 'test' },
    };
    const error = new Error('Subscriber failed');
    let seenStates: boolean[];
    let result: CommandResult<object>;
    let reportError: sinon.SinonStub;
    let unsubscribe: (() => void)[];
    let fetchStub: sinon.SinonStub;

    beforeEach(async () => {
        seenStates = [];
        // Formatting the thrown value fails, as it can for an error with a throwing inspector.
        reportError = sinon.stub(console, 'error').callsFake((...args: unknown[]) => {
            if (args.includes(error)) throw new Error('Could not format the error');
        });
        fetchStub = context.fetchHelper.stubFetch();
        fetchStub.resolves({ status: 200, json: async () => responseData });
        unsubscribe = [
            subscribeToCommandExecutionState(context.command, () => { throw error; }),
            subscribeToCommandExecutionState(context.command, () => seenStates.push(getCommandExecutionState(context.command).isExecuting)),
        ];

        result = await context.command.execute();
    });

    afterEach(() => {
        unsubscribe.forEach(remove => remove());
        reportError.restore();
        context.fetchHelper.restore();
    });

    it('should send the request', () => fetchStub.calledOnce.should.be.true);
    it('should return the successful result', () => result.isSuccess.should.be.true);
    it('should notify the other subscriber of both transitions', () => seenStates.should.deep.equal([true, false]));
    it('should end idle', () => getCommandExecutionState(context.command).isExecuting.should.be.false);
    it('should report the failure without the error at both transitions', () => reportError.getCalls().filter(call => call.args.length === 1).length.should.equal(2));
}));
