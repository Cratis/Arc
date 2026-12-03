// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../../given.js';
import { CommandResult, getCommandExecutionState, subscribeToCommandExecutionState } from '../../index.js';
import { a_command } from '../given/a_command.js';
import { SomeCommand } from '../SomeCommand.js';

describe('when executing a command with overlapping executions', given(a_command, context => {
    let beforeExecution: boolean;
    let whileOneIsPending: boolean;
    let whileBothArePending: boolean;
    let otherCommandIsExecuting: boolean;
    let afterOneFails: boolean;
    let afterBothSettle: boolean;
    let notifications: boolean[];
    let earlyNotifications: boolean[];

    beforeEach(async () => {
        notifications = [];
        earlyNotifications = [];
        const { command } = context;
        const fetchStub = context.fetchHelper.stubFetch();
        const readState = () => getCommandExecutionState(command).isExecuting;
        const unsubscribe = subscribeToCommandExecutionState(command, () => notifications.push(readState()));
        const unsubscribeEarly = subscribeToCommandExecutionState(command, () => earlyNotifications.push(readState()));
        const firstRequest = Promise.withResolvers<Response>();
        const secondRequest = Promise.withResolvers<Response>();
        fetchStub.onFirstCall().returns(firstRequest.promise);
        fetchStub.onSecondCall().returns(secondRequest.promise);

        beforeExecution = readState();
        const first = command.execute();
        whileOneIsPending = readState();
        unsubscribeEarly();
        const second = command.execute();
        whileBothArePending = readState();
        otherCommandIsExecuting = getCommandExecutionState(new SomeCommand()).isExecuting;

        firstRequest.reject(new Error('Network error'));
        await first;
        afterOneFails = readState();

        secondRequest.resolve(Response.json({ ...CommandResult.empty, correlationId: CommandResult.empty.correlationId.toString() }));
        await second;
        afterBothSettle = readState();
        unsubscribe();
    });

    afterEach(() => context.fetchStub.restore());

    it('should be idle initially', () => beforeExecution.should.be.false);
    it('should be executing while one or both executions are pending', () => {
        whileOneIsPending.should.be.true;
        whileBothArePending.should.be.true;
    });
    it('should not report an execution for another instance of the same command', () => otherCommandIsExecuting.should.be.false);
    it('should stay executing when one of the pending executions fails', () => afterOneFails.should.be.true);
    it('should be idle after the last execution settles', () => afterBothSettle.should.be.false);
    it('should notify subscribers only when the execution state changes', () => notifications.should.deep.equal([true, false]));
    it('should stop notifying an unsubscribed listener', () => earlyNotifications.should.deep.equal([true]));
}));
