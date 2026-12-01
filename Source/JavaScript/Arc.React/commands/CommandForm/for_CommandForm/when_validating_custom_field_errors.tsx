// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, render } from '@testing-library/react';
import { expect } from 'chai';
import sinon from 'sinon';
import { Guid } from '@cratis/fundamentals';
import { Command, CommandResult, type ICommandResult } from '@cratis/arc/commands';
import { PropertyDescriptor } from '@cratis/arc/reflection';
import { CommandForm } from '../CommandForm.js';
import { useCommandFormContext, type CommandFormContextValue, type CommandFormHandle } from '../CommandFormContext.js';
import { a_command_form_context } from './given/a_command_form_context.js';

class ExampleCommand extends Command<{ code?: string }> {
    readonly route = '/examples/code';
    readonly propertyDescriptors = [new PropertyDescriptor('code', String, true)];
    code?: string;
    get requestParameters(): string[] { return []; }
    constructor() { super(Object, false); }
}

const httpResponse = () => new Response(JSON.stringify({
    correlationId: Guid.empty.toString(),
    isSuccess: true,
    isAuthorized: true,
    isValid: true,
    hasExceptions: false,
    validationResults: [],
    exceptionMessages: [],
    exceptionStackTrace: '',
    authorizationFailureReason: '',
    response: { accepted: true },
}), { status: 200, headers: { 'Content-Type': 'application/json' } });

const messagesOf = (result?: ICommandResult<unknown>) => result?.validationResults.map((error) => error.message);

describe('when validating custom field errors', () => {
    let context: CommandFormContextValue<ExampleCommand>;
    let handle: React.RefObject<CommandFormHandle>;
    let fetchStub: sinon.SinonStub;
    let beforeExecute: sinon.SinonSpy;
    let success: sinon.SinonSpy;
    let failed: sinon.SinonSpy;
    let validationFailure: sinon.SinonSpy;

    const Probe = () => {
        context = useCommandFormContext<ExampleCommand>();
        return null;
    };
    const mount = async () => {
        render(
            <CommandForm command={ExampleCommand} formRef={handle} onBeforeExecute={beforeExecute}
                onSuccess={success} onFailed={failed} onValidationFailure={validationFailure}>
                <Probe />
            </CommandForm>,
            { wrapper: new a_command_form_context().createWrapper() },
        );
        await act(() => Promise.resolve());
    };
    const validateThrough = (surface: 'context' | 'ref', captured: CommandFormContextValue<ExampleCommand>) =>
        surface === 'context' ? captured.validateCustomFieldErrors!() : handle.current!.validateCustomFieldErrors!();

    beforeEach(() => {
        handle = React.createRef<CommandFormHandle>();
        fetchStub = sinon.stub(globalThis, 'fetch').callsFake(async () => httpResponse());
        beforeExecute = sinon.spy((command: ExampleCommand) => command);
        success = sinon.spy();
        failed = sinon.spy();
        validationFailure = sinon.spy();
    });
    afterEach(() => { fetchStub.restore(); });

    for (const surface of ['context', 'ref'] as const) {
        describe(`through the ${surface}`, () => {
            it('refuses an error set earlier in the same event without executing the command', async () => {
                await mount();
                const captured = context;
                let result: ICommandResult<unknown> | undefined;
                await act(async () => {
                    captured.setCustomFieldError('code', 'Example format error');
                    result = validateThrough(surface, captured);
                });
                expect(result).to.be.instanceOf(CommandResult);
                expect(result!.isSuccess).to.equal(false);
                expect(result!.isValid).to.equal(false);
                expect(result!.validationResults.flatMap((error) => error.members)).to.deep.equal(['code']);
                expect(messagesOf(result)).to.deep.equal(['Example format error']);
                expect(fetchStub.callCount).to.equal(0);
                expect(beforeExecute.callCount).to.equal(0);
                expect(success.callCount).to.equal(0);
                expect(handle.current!.isExecuting).to.equal(false);
            });

            it('publishes the refusal as the command result and withdraws it when the error is cleared', async () => {
                await mount();
                let result: ICommandResult<unknown> | undefined;
                await act(async () => {
                    context.setCustomFieldError('code', 'Example format error');
                    result = validateThrough(surface, context);
                });
                expect(context.commandResult).to.equal(result);

                await act(async () => { context.setCustomFieldError('code', undefined); });
                expect(context.commandResult).to.equal(undefined);
            });

            it('calls the failure callbacks once for each refusal', async () => {
                await mount();
                let first: ICommandResult<unknown> | undefined;
                await act(async () => {
                    context.setCustomFieldError('code', 'Example format error');
                    first = validateThrough(surface, context);
                });
                expect(failed.callCount).to.equal(1);
                expect(validationFailure.callCount).to.equal(1);
                expect(failed.firstCall.args[0]).to.equal(first);
                expect(validationFailure.firstCall.args[0]).to.equal(first!.validationResults);

                await act(async () => { validateThrough(surface, context); });
                expect(failed.callCount).to.equal(2);
                expect(validationFailure.callCount).to.equal(2);
            });

            it('does nothing when there is no custom error', async () => {
                await mount();
                let result: ICommandResult<unknown> | undefined;
                await act(async () => { result = validateThrough(surface, context); });
                expect(result).to.equal(undefined);
                expect(context.commandResult).to.equal(undefined);
                expect(failed.callCount).to.equal(0);
                expect(validationFailure.callCount).to.equal(0);
                expect(fetchStub.callCount).to.equal(0);
                expect(beforeExecute.callCount).to.equal(0);
            });

            it('does nothing once a previously set error has been cleared in the same event', async () => {
                await mount();
                const captured = context;
                let result: ICommandResult<unknown> | undefined;
                await act(async () => {
                    captured.setCustomFieldError('code', 'Example format error');
                    captured.setCustomFieldError('code', '');
                    result = validateThrough(surface, captured);
                });
                expect(result).to.equal(undefined);
                expect(failed.callCount).to.equal(0);
                expect(validationFailure.callCount).to.equal(0);
            });
        });
    }

    it('publishes the same refusal that executing the form does', async () => {
        await mount();
        let validated: ICommandResult<unknown> | undefined;
        let executed!: ICommandResult<unknown>;
        await act(async () => {
            context.setCustomFieldError('code', 'Example format error');
            validated = handle.current!.validateCustomFieldErrors!();
        });
        const published = context.commandResult;
        await act(async () => { executed = await handle.current!.execute(); });

        expect(published).to.equal(validated);
        expect(context.commandResult).to.equal(executed);
        expect(messagesOf(executed)).to.deep.equal(messagesOf(validated));
        expect(executed.validationResults.map((error) => error.members))
            .to.deep.equal(validated!.validationResults.map((error) => error.members));
        expect(fetchStub.callCount).to.equal(0);
    });

    it('leaves the command to be executed by the caller when nothing refuses it', async () => {
        await mount();
        let executed!: ICommandResult<unknown>;
        await act(async () => {
            expect(handle.current!.validateCustomFieldErrors!()).to.equal(undefined);
            executed = await handle.current!.execute();
        });
        expect(executed.isSuccess).to.equal(true);
        expect(fetchStub.callCount).to.equal(1);
        expect(success.callCount).to.equal(1);
    });
});
