// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { Globals } from '@cratis/arc';
import { Command, type ICommandResult } from '@cratis/arc/commands';
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { createCatalogRegistry, createValidationFormatter } from '@cratis/arc/localization/catalog';
import { QueryFor, QueryInstanceCache } from '@cratis/arc/queries';
import { PropertyDescriptor } from '@cratis/arc/reflection';
import { ValidationResultReason, ValidationResultReasonDetail, ValidationResultSeverity, type ValidationResult } from '@cratis/arc/validation';
import { Arc } from '../../../Arc.js';
import { QueryInstanceCacheContext } from '../../../queries/QueryInstanceCacheContext.js';
import { useQuery } from '../../../queries/useQuery.js';
import { CommandFeedback } from '../../CommandFeedback.js';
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
    vi.restoreAllMocks();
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

const codeRefusal = (failure: Record<string, unknown>, language?: string) => Response.json({
    correlationId: '00000000-0000-0000-0000-000000000000',
    isSuccess: false, isAuthorized: true, isValid: false, hasExceptions: false,
    response: null, exceptionMessages: [], exceptionStackTrace: '', authorizationFailureReason: '',
    validationResults: [{ severity: ValidationResultSeverity.Error, members: ['code'], ...failure }],
}, { headers: language ? { 'Content-Language': language } : undefined });

function deferServerRefusal() {
    let reply!: (result: Response) => void;
    const waiting = new Promise<Response>(resolve => { reply = resolve; });
    const requests = vi.fn<typeof globalThis.fetch>(() => waiting);
    vi.stubGlobal('fetch', vi.fn<typeof globalThis.fetch>((url, options) =>
        String(url).endsWith('/api/format-validation')
            ? requests(url, options)
            : Promise.resolve(Response.json({ id: '', name: '', roles: [], details: {} }))));
    return { reply, requests };
}

function RefusalDialog({ result }: { result?: ICommandResult<unknown> }) {
    return <div role='dialog' aria-label='Submission feedback'>
        <CommandFeedback result={result} fieldContext={() => ({ fieldName: 'code', fieldTitle: 'Code' })} />
    </div>;
}

it.each(['localized', 'English fallback'] as const)('renders a retained authored refusal after switching: %s', async mode => {
    const { reply, requests } = deferServerRefusal();
    const registry = createCatalogRegistry({ default: 'en', catalog: [{
        en: () => ({ 'booking.seatsRemaining': '{count, number} seats remain.' }),
        ...(mode === 'localized' && { nb: () => ({ 'booking.seatsRemaining': '{count, number} seter igjen.' }) }),
    }] });
    const store = createLocale({ catalogue, catalogRegistry: registry });
    await store.ready;
    const formRef = React.createRef<CommandFormHandle>();
    render(<Arc locale={store}>{form({ command: UpdateCode, formRef, initialValues: { code: 'abc' } })}</Arc>);

    let execution!: Promise<ICommandResult<unknown>>;
    act(() => { execution = formRef.current!.execute(); });
    await act(async () => {
        reply(codeRefusal({
            message: 'Only three seats remain.', reason: 'rule', reasonDetail: 'SeatLimit', messageId: 'booking.seatsRemaining', messageArguments: { count: 3 },
        }, 'en'));
        await execution;
    });
    expect(screen.getByText('3 seats remain.')).toBeDefined();
    await act(async () => { await store.setLanguage!('nb'); });

    const feedback = screen.getByText(mode === 'localized' ? '3 seter igjen.' : '3 seats remain.');
    expect(feedback.closest('[lang]')?.getAttribute('lang')).toBe(mode === 'localized' ? 'nb' : 'en');
    expect(requests).toHaveBeenCalledTimes(1);
});

it.each(['before', 'after'] as const)('presents one refusal in the active language when switching %s the reply', async when => {
    const { reply, requests } = deferServerRefusal();
    const registry = createCatalogRegistry({ default: 'en', catalog: [{ nb: () => ({
        'arc.validation.requiredField': '{field} er påkrevd.',
    }) }] });
    const store = createLocale({ catalogue, catalogRegistry: registry });
    await store.ready;
    const formRef = React.createRef<CommandFormHandle>();
    const validation = vi.spyOn(UpdateCode.prototype, 'validateClientSide');
    const onFailed = vi.fn();
    function Content() {
        const [result, setResult] = React.useState<ICommandResult<unknown>>();
        return <>{form({ command: UpdateCode, formRef, onFailed: failure => { onFailed(failure); setResult(failure); } })}
            <RefusalDialog result={result} />
        </>;
    }
    render(<Arc locale={store}><Content /></Arc>);
    const input = screen.getByRole('textbox', { name: /Code/ }) as HTMLInputElement;
    fireEvent.change(input, { target: { value: 'my draft' } });
    let execution!: Promise<ICommandResult<unknown>>;
    act(() => { execution = formRef.current!.execute(); });
    expect(new Headers(requests.mock.lastCall?.[1]?.headers).get('Accept-Language')).toBe('en');
    const validationsAtSubmission = validation.mock.calls.length;
    const respond = () => act(async () => {
        reply(codeRefusal({ message: 'Original English refusal.', reason: 'rule', reasonDetail: 'Required', messageArguments: { field: 'code' } }, 'en'));
        await execution;
    });
    if (when === 'after') {
        await respond();
        expect(screen.getAllByText('Code is required.')).toHaveLength(2);
    }
    await act(async () => { await store.setLanguage!('nb'); });
    if (when === 'before') await respond();

    const [field] = screen.getAllByText('Code er påkrevd.');
    const dialog = within(screen.getByRole('dialog'));
    expect(dialog.getByRole('alert').textContent).toBe(field.textContent);
    expect(field.closest('[aria-live]')?.textContent).toBe(field.textContent);
    expect(screen.queryByText('Code is required.')).toBeNull();
    expect(input.value).toBe('my draft');
    expect(requests).toHaveBeenCalledTimes(1);
    expect(validation).toHaveBeenCalledTimes(validationsAtSubmission);
    expect(onFailed).toHaveBeenCalledTimes(1);
    expect(onFailed.mock.lastCall?.[0]).toMatchObject({ replyLanguage: 'en', validationResults: [{
        replyLanguage: 'en', message: 'Original English refusal.', reason: 'rule', reasonDetail: 'Required',
        messageArguments: { field: 'code' }, members: ['code'],
    }] });
});

it.each([{ header: 'fr-CA', language: 'fr-CA' }, { header: undefined, language: undefined }])(
    'preserves authored feedback with reply language $language when Content-Language is $header',
    async ({ header, language }) => {
        const { reply, requests } = deferServerRefusal();
        const store = createLocale({ catalogue });
        const formRef = React.createRef<CommandFormHandle>();
        const authored = 'This code is reserved by another team.';
        function Content() {
            const [result, setResult] = React.useState<ICommandResult<unknown>>();
            return <>{form({ command: UpdateCode, formRef, initialValues: { code: 'abc' }, onFailed: setResult })}
                <RefusalDialog result={result} />
            </>;
        }
        render(<Arc locale={store}><Content /></Arc>);
        let execution!: Promise<ICommandResult<unknown>>;
        act(() => { execution = formRef.current!.execute(); });
        await act(async () => { await store.setLanguage!('nb'); });
        await act(async () => {
            reply(codeRefusal({ message: authored }, header));
            await execution;
        });

        const [field, detail] = screen.getAllByText(authored);
        expect(field.getAttribute('lang')).toBe(language ?? null);
        expect(detail.getAttribute('lang')).toBe(language ?? null);
        const summary = 'Forespørselen kunne ikke fullføres. Prøv igjen.';
        const fieldLiveRegion = within(field.closest<HTMLElement>('[aria-live]')!);
        const alert = within(screen.getByRole('dialog')).getByRole('alert');
        if (language) {
            expect(fieldLiveRegion.getByText(summary).hasAttribute('lang')).toBe(false);
            expect(within(alert).getByText(summary).hasAttribute('lang')).toBe(false);
        } else {
            expect(fieldLiveRegion.queryByText(summary)).toBeNull();
            expect(within(alert).queryByText(summary)).toBeNull();
        }
        expect(within(alert).getByText(authored)).toBe(detail);
        expect((await execution).replyLanguage).toBe(language);
        expect(requests).toHaveBeenCalledTimes(1);
    },
);

it.each(['legacy', 'missing', 'translated'] as const)('marks English framework fallback when the catalog is %s', async mode => {
    stubServer('Original message.', undefined, { reason: 'rule', reasonDetail: 'Arc.PageMin', messageArguments: { min: 2 } });
    const english = 'The page number must be at least 2.';
    const norwegian = 'Sidenummeret må være minst 2.';
    const registry = mode === 'legacy' ? undefined : createCatalogRegistry({
        default: 'en',
        catalog: [{ nb: (): Record<string, string> => mode === 'translated' ? { 'arc.validation.pageMin': norwegian } : {} }],
    });
    const store = createLocale({ catalogue, catalogRegistry: registry });
    await store.setLanguage!('nb');
    const formRef = React.createRef<CommandFormHandle>();
    function Content() {
        const [result, setResult] = React.useState<ICommandResult<unknown>>();
        return <>{form({ command: UpdateCode, formRef, initialValues: { code: 'abc' }, onFailed: setResult })}
            <RefusalDialog result={result} />
        </>;
    }
    render(<Arc locale={store}><Content /></Arc>);
    await act(async () => { await formRef.current!.execute(); });

    const expected = mode === 'translated' ? norwegian : english;
    const lang = mode === 'translated' ? null : 'en';
    const [field, detail] = screen.getAllByText(expected);
    expect(field.getAttribute('lang')).toBe(lang);
    expect(detail.getAttribute('lang')).toBe(lang);
    expect(within(screen.getByRole('dialog')).getByText(expected)).toBe(detail);
});

class CodeSeedQuery extends QueryFor<{ code: string }> {
    readonly route = '/api/code-seed';
    readonly parameterDescriptors = [];
    readonly requiredRequestParameters = [];
    readonly defaultValue = { code: '' };
    constructor() { super(Object, false); }
}

it.each([false, true])('keeps the draft and refusal when the locale refreshes population (cached: %s)', async cached => {
    let norwegianReplies = 0;
    const fetch = vi.fn<typeof globalThis.fetch>(async (url, options) => {
        switch (new URL(String(url), 'http://localhost').pathname) {
            case '/api/code-seed': {
                const language = new Headers(options?.headers).get('Accept-Language');
                const code = language === 'nb' ? `Seed (nb ${++norwegianReplies})` : `Seed (${language})`;
                return Response.json({ data: { code }, isSuccess: true, isAuthorized: true, isValid: true,
                    validationResults: [], exceptionMessages: [], paging: { page: 0, size: 0, totalItems: 0, totalPages: 0 } });
            }
            case '/api/format-validation': return codeRefusal({ message: 'Required.', reason: 'rule', reasonDetail: 'Required' }, 'en');
            default: return Response.json({ id: '', name: '', roles: [], details: {} });
        }
    });
    vi.stubGlobal('fetch', fetch);
    const store = createLocale({ catalogue, defaultLocale: cached ? 'nb' : 'en' });
    const formRef = React.createRef<CommandFormHandle>();
    const validation = vi.spyOn(UpdateCode.prototype, 'validateClientSide');
    const cache = new QueryInstanceCache();
    function WarmPopulation() {
        const [result] = useQuery<{ code: string }, CodeSeedQuery>(CodeSeedQuery);
        return <output>{result.data.code}</output>;
    }
    const withCache = (child: React.ReactNode) => <Arc locale={store}>
        <QueryInstanceCacheContext.Provider value={cache}>{child}</QueryInstanceCacheContext.Provider>
    </Arc>;
    const rendered = render(withCache(cached ? <WarmPopulation /> : null));
    if (cached) {
        await screen.findByText('Seed (nb 1)');
        rendered.rerender(withCache(null));
        await act(async () => { await store.setLanguage!('en'); });
    }
    rendered.rerender(withCache(form({ command: UpdateCode, formRef, populateFromQuery: CodeSeedQuery, validateOn: 'change' })));
    const input = screen.getByRole('textbox', { name: /Code/ }) as HTMLInputElement;
    await waitFor(() => expect(input.value).toBe('Seed (en)'));
    fireEvent.change(input, { target: { value: 'my draft' } });
    await act(async () => { await formRef.current!.execute(); });
    expect(screen.getByText('Code is required.')).toBeDefined();
    const validations = validation.mock.calls.length;

    await act(async () => { await store.setLanguage!('nb'); });

    expect(norwegianReplies).toBe(cached ? 2 : 1);
    expect(input.value).toBe('my draft');
    expect(screen.getByText('Code er påkrevd.')).toBeDefined();
    expect(validation).toHaveBeenCalledTimes(validations);
    expect(fetch.mock.calls.filter(([url]) => String(url).endsWith('/api/format-validation'))).toHaveLength(1);
    fireEvent.change(input, { target: { value: 'updated draft' } });
    expect(validation.mock.calls.length).toBeGreaterThan(validations);
    rendered.unmount();
    cache.dispose();
});
