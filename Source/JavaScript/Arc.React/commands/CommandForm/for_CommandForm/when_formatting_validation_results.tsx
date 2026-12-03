// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, render, screen } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { Globals } from '@cratis/arc';
import { Command } from '@cratis/arc/commands';
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { createCatalogRegistry, createValidationFormatter } from '@cratis/arc/localization/catalog';
import { PropertyDescriptor } from '@cratis/arc/reflection';
import { ValidationResultReason, ValidationResultReasonDetail, ValidationResultSeverity, type ValidationResult } from '@cratis/arc/validation';
import { Arc } from '../../../Arc.js';
import { CommandForm, useCommandFormContext, type CommandFormProps } from '../CommandForm.js';
import { CommandFormDefaults } from '../CommandFormDefaults.js';
import type { CommandFormHandle } from '../CommandFormContext.js';
import { InputTextField } from '../fields/InputTextField.js';
import { a_command_form_context } from './given/a_command_form_context.js';

// The server-mode shape: descriptors are present but there is no generated rule validator.
class UpdateCode extends Command<{ code: string }> {
    readonly route = '/api/format-validation';
    readonly propertyDescriptors = [new PropertyDescriptor('code', String, false)];
    code!: string;
    get requestParameters(): string[] { return []; }
    constructor() { super(Object, false); }
}

const catalogue = defineTranslations('en', { code: 'Code' }, { nb: { code: 'Kode' } });
const originalGlobals = { ...Globals };

afterEach(() => {
    cleanup();
    Object.assign(Globals, originalGlobals);
    vi.unstubAllGlobals();
});

function stubServer(message: string, summary?: string, descriptor?: Pick<ValidationResult, 'reason' | 'reasonDetail' | 'messageArguments'>) {
    const error = (message: string, members: string[]) => ({ severity: ValidationResultSeverity.Error, message, members });
    const fetch = vi.fn<typeof globalThis.fetch>(async (url) => String(url).endsWith('/api/format-validation')
        ? Response.json({
            correlationId: '00000000-0000-0000-0000-000000000000',
            isSuccess: false, isAuthorized: true, isValid: false, hasExceptions: false,
            response: null, exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '',
            validationResults: [{ ...error(message, ['code']), ...descriptor }, ...(summary ? [error(summary, [])] : [])],
        })
        : Response.json({ id: '', name: '', roles: [], details: {} }));
    vi.stubGlobal('fetch', fetch);
    return fetch;
}

function form(props: CommandFormProps<UpdateCode>) {
    return <CommandForm {...props}>
        <InputTextField<UpdateCode> title='Code' value={command => command.code} />
        {props.children}
    </CommandForm>;
}

it('localizes a local required failure, updates it on a locale change and never sends the command', async () => {
    const fetch = stubServer('unexpected server result');
    const store = createLocale({ catalogue });
    const formRef = React.createRef<CommandFormHandle>();
    const onValidationFailure = vi.fn();
    render(<Arc locale={store}>{form({ command: UpdateCode, formRef, onValidationFailure })}</Arc>);
    await act(async () => { await formRef.current!.execute(); });
    expect(screen.getByText('Code is required.')).toBeDefined();
    expect(onValidationFailure.mock.lastCall?.[0][0]).toMatchObject({
        reason: ValidationResultReason.Rule, reasonDetail: ValidationResultReasonDetail.Required, members: ['code'],
    });
    const input = screen.getByLabelText(/Code/);
    act(() => { store.setLocale('nb'); });
    expect(screen.getByText('Code er påkrevd.')).toBeDefined();
    expect(screen.getByLabelText(/Code/)).toBe(input);
    expect(fetch.mock.calls.some(([url]) => String(url).endsWith('/api/format-validation'))).toBe(false);
});

it.each(['Koden ble avvist av serveren.', 'Code is required.'])('displays the authored server message verbatim: %s', async message => {
    const fetch = stubServer(message);
    const store = createLocale({ catalogue, defaultLocale: 'nb' });
    const formRef = React.createRef<CommandFormHandle>();
    render(<Arc locale={store}>{form({ command: UpdateCode, formRef, initialValues: { code: 'abc' } })}</Arc>);
    await act(async () => { await formRef.current!.execute(); });
    expect(fetch.mock.calls.some(([url, options]) => String(url).endsWith('/api/format-validation') &&
        new Headers(options?.headers).get('Accept-Language') === 'nb')).toBe(true);
    expect(screen.getByText(message)).toBeDefined();
});

it('renders server message arguments with the catalog formatter and the field title', async () => {
    stubServer('The code is too short.', undefined, { reason: ValidationResultReason.Rule, reasonDetail: 'CodeLength', messageArguments: { min: 5 } });
    const registry = createCatalogRegistry({
        default: 'en', catalog: [{ fr: () => ({ 'app.code.minimum': '{field} : au moins {min, number} caractères.' }) }],
    });
    const formatter = createValidationFormatter(await registry.load('fr'), { 'rule/CodeLength': 'app.code.minimum' });
    const formRef = React.createRef<CommandFormHandle>();
    render(form({ command: UpdateCode, formRef, initialValues: { code: 'abc' }, formatValidationResult: formatter.formatValidationResult }),
        { wrapper: new a_command_form_context().createWrapper() });

    await act(async () => { await formRef.current!.execute(); });

    expect(screen.getByText('Code : au moins 5 caractères.')).toBeDefined();
});

it.each(['form', 'defaults'])('uses the %s formatter for the titled field and summary without changing originals or custom errors', async source => {
    const fieldMessage = 'original field rejection';
    const summaryMessage = 'original form rejection';
    stubServer(fieldMessage, summaryMessage);
    const formRef = React.createRef<CommandFormHandle>();
    const onValidationFailure = vi.fn();
    const formatValidationResult: NonNullable<CommandFormProps<UpdateCode>['formatValidationResult']> =
        (result, context) => `${context.fieldTitle ?? 'Form'}${context.fieldName ? ` (${context.fieldName})` : ''}: ${result.message}`;
    const CustomError = () => {
        const context = useCommandFormContext<UpdateCode>();
        return <button type='button' onClick={() => context.setCustomFieldError('code', 'keep this custom error')}>Set error</button>;
    };
    const content = form({
        command: UpdateCode, initialValues: { code: 'abc' }, formRef, onValidationFailure, children: <CustomError />,
        formatValidationResult: source === 'form' ? formatValidationResult : undefined,
    });
    render(<CommandFormDefaults value={{ formatValidationResult: source === 'defaults' ? formatValidationResult : () => 'not used' }}>
        {content}
    </CommandFormDefaults>, { wrapper: new a_command_form_context().createWrapper() });
    await act(async () => {
        const result = await formRef.current!.execute();
        expect(onValidationFailure.mock.lastCall?.[0]).toBe(result.validationResults);
        expect(result.validationResults.map(error => error.message)).toEqual([fieldMessage, summaryMessage]);
    });
    expect(screen.getByText(`Code (code): ${fieldMessage}`)).toBeDefined();
    expect(screen.getByText(`Form: ${summaryMessage}`)).toBeDefined();
    act(() => { screen.getByRole('button', { name: 'Set error' }).click(); });
    expect(screen.getByText('keep this custom error')).toBeDefined();
});
