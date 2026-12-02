// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { act, renderHook } from '@testing-library/react';
import { Command, CommandResult } from '@cratis/arc/commands';
import { PropertyDescriptor } from '@cratis/arc/reflection';
import sinon from 'sinon';
import { useCommand, useCommandExecutionState } from '../index.js';

class GeneratedCommand extends Command<{ isExecuting: string }> {
    readonly route = '/save';
    readonly propertyDescriptors = [new PropertyDescriptor('isExecuting', String)];
    readonly requestParameters: string[] = [];
    isExecuting = 'payload';

    constructor() {
        super(Object, false);
    }

    static use() {
        return useCommand(GeneratedCommand);
    }
}

describe('when executing a generated command', () => {
    let fetchStub: sinon.SinonStub;
    let beforeExecution: boolean;
    let duringExecution: boolean;
    let afterExecution: boolean;
    let payload: string;

    beforeEach(async () => {
        const request = Promise.withResolvers<Response>();
        fetchStub = sinon.stub(globalThis, 'fetch').returns(request.promise);
        const { result } = renderHook(() => {
            const [command] = GeneratedCommand.use();
            return { command, isExecuting: useCommandExecutionState(command).isExecuting };
        });

        beforeExecution = result.current.isExecuting;
        let execution: Promise<CommandResult> | undefined;
        act(() => { execution = result.current.command.execute(); });
        duringExecution = result.current.isExecuting;

        await act(async () => {
            request.resolve(Response.json({ ...CommandResult.empty, correlationId: CommandResult.empty.correlationId.toString() }));
            await execution;
        });
        afterExecution = result.current.isExecuting;
        payload = result.current.command.isExecuting;
    });

    afterEach(() => fetchStub.restore());

    it('should render idle before execution', () => beforeExecution.should.be.false);
    it('should re-render as executing while the request is pending', () => duringExecution.should.be.true);
    it('should re-render as idle when the request settles', () => afterExecution.should.be.false);
    it('should preserve a payload property named isExecuting', () => payload.should.equal('payload'));
});
