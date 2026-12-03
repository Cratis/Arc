// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React, { Suspense, useContext } from 'react';
import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { renderToString } from 'react-dom/server';
import { Globals } from '@cratis/arc';
import { createLocale, defineTranslations } from '@cratis/arc/localization';
import { Arc } from '../Arc.js';
import { ArcContext } from '../ArcContext.js';
import { useLocale, useTranslation } from '../localization/useLocale.js';
import { useCommand } from '../commands/useCommand.js';
import { ConfiguredCommand } from '../commands/for_useCommand/ConfiguredCommand.js';
import { useQuery } from '../queries/useQuery.js';
import { useSuspenseQuery } from '../queries/useSuspenseQuery.js';
import { FakeQuery, type FakeQueryResult } from '../queries/for_useQuery/FakeQuery.js';

const catalogue = defineTranslations('en', { title: 'Name' }, { nb: { title: 'Navn' } });
const originalGlobals = { ...Globals };
const originalLang = document.documentElement.getAttribute('lang');

afterEach(() => {
    cleanup();
    Object.assign(Globals, originalGlobals);
    if (originalLang === null) document.documentElement.removeAttribute('lang');
    else document.documentElement.lang = originalLang;
    vi.unstubAllGlobals();
});

function mockFetch() {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({
        id: '', name: '', roles: [], details: {}, data: [],
        isSuccess: true, isValid: true, isAuthorized: true, validationResults: [],
    }));
    vi.stubGlobal('fetch', fetch);
    return fetch;
}

function TranslatedField() {
    const selection = useLocale();
    const context = useContext(ArcContext);
    const text = useTranslation(catalogue);
    return <>
        <label>{text.title}<input defaultValue="" /></label>
        <button onClick={() => context.locale?.setLocale('nb')}>{selection?.locale ?? 'unset'}</button>
    </>;
}

it('updates translated text and document language without losing an uncontrolled input', () => {
    mockFetch();
    document.documentElement.lang = 'fr';
    const store = createLocale({ catalogue });
    const view = render(<Arc locale={store}><TranslatedField /></Arc>);
    const input = screen.getByLabelText('Name');
    fireEvent.change(input, { target: { value: 'Ada' } });
    fireEvent.click(screen.getByRole('button', { name: 'en' }));

    expect(document.documentElement.lang).toBe('nb');
    expect(screen.getByLabelText('Navn')).toBe(input);
    expect((input as HTMLInputElement).value).toBe('Ada');
    expect(store.getSnapshot().locale).toBe('nb');
    view.unmount();
    expect(document.documentElement.lang).toBe('fr');
});

it('renders the fallback without setting document language or a request header', async () => {
    const fetch = mockFetch();
    document.documentElement.lang = 'fr';
    render(<Arc origin="http://localhost"><TranslatedField /><Caller /></Arc>);
    expect(screen.getByLabelText('Name')).toBeDefined();
    expect(screen.getByRole('button', { name: 'unset' })).toBeDefined();
    await waitFor(() => {
        const call = fetch.mock.calls.find(([url]) => String(url).endsWith('/api/fake-query'));
        expect(call).toBeDefined();
        expect(new Headers(call?.[1]?.headers).has('Accept-Language')).toBe(false);
    });
    expect(document.documentElement.lang).toBe('fr');
});

it('uses isolated server snapshots without writing the document language', () => {
    const first = createLocale({ catalogue });
    const second = createLocale({ catalogue, defaultLocale: 'nb' });
    first.setLocale('nb');
    document.documentElement.lang = 'fr';
    expect(renderToString(<Arc locale={first}><TranslatedField /></Arc>)).toContain('Name');
    expect(renderToString(<Arc locale={second}><TranslatedField /></Arc>)).toContain('Navn');
    expect(document.documentElement.lang).toBe('fr');
    expect(Globals.locale).toBeUndefined();
});

class ExplicitLanguageCommand extends ConfiguredCommand {
    constructor() {
        super();
        this.setHttpHeadersCallback(() => new Headers({ 'accept-language': 'en-GB' }));
    }
}

function Caller() {
    useQuery(FakeQuery);
    const [command] = useCommand(ExplicitLanguageCommand, { name: 'Ada' });
    return <button onClick={() => void command.execute()}>Save</button>;
}

it('refetches an unchanged query after a switch and keeps the command instance override', async () => {
    const fetch = mockFetch();
    const store = createLocale({ catalogue });
    const headers = (route: string) => fetch.mock.calls
        .filter(call => String(call[0]).endsWith(route))
        .map(call => new Headers(call[1]?.headers).get('Accept-Language'));
    render(<Arc locale={store} origin="http://localhost" httpHeadersCallback={() => ({ 'X-Provider': 'configured' })}><Caller /></Arc>);
    await waitFor(() => expect(headers('/api/fake-query')).toEqual(['en']));
    act(() => store.setLocale('nb'));
    await waitFor(() => expect(headers('/api/fake-query')).toEqual(['en', 'nb']));
    fireEvent.click(screen.getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(headers('/save')).toEqual(['en-GB']));
    const requests = fetch.mock.calls.filter(call => /\/(save|fake-query)$/.test(String(call[0])));
    expect(requests.map(call => new Headers(call[1]?.headers).get('X-Provider'))).toEqual(['configured', 'configured', 'configured']);
});

function SuspenseQueryCaller({ id }: { id: string }) {
    const [result] = useSuspenseQuery<FakeQueryResult[], FakeQuery>(FakeQuery);
    return <output aria-label={id}>{result.data[0]?.name}</output>;
}

it('scopes suspense results to each Arc and rejects a pending result from the previous locale', async () => {
    const pending: { locale: string | null; reply: (response: Response) => void }[] = [];
    vi.stubGlobal('fetch', (url: URL, init: RequestInit) => {
        if (String(url).endsWith('/api/fake-query')) {
            return new Promise<Response>(reply => pending.push({ locale: new Headers(init.headers).get('Accept-Language'), reply }));
        }
        return Promise.resolve(Response.json({ id: '', name: '', roles: [], details: {} }));
    });
    const first = createLocale({ catalogue });
    const second = createLocale({ catalogue, defaultLocale: 'nb' });
    render(<>
        <Arc locale={first} origin="http://localhost"><Suspense fallback={<p>Loading first</p>}><SuspenseQueryCaller id="first" /></Suspense></Arc>
        <Arc locale={second} origin="http://localhost"><Suspense fallback={<p>Loading second</p>}><SuspenseQueryCaller id="second" /></Suspense></Arc>
    </>);
    const result = (name: string) => Response.json({
        data: [{ name }], isSuccess: true, isValid: true, isAuthorized: true,
        validationResults: [], paging: { page: 0, size: 0, totalItems: 1, totalPages: 1 },
    });
    await waitFor(() => expect(pending.map(request => request.locale)).toEqual(['en', 'nb']));
    await act(async () => pending[1].reply(result('second root')));
    act(() => first.setLocale('nb'));
    await waitFor(() => expect(pending.map(request => request.locale)).toEqual(['en', 'nb', 'nb']));
    await act(async () => pending[0].reply(result('old result')));
    expect(screen.queryByText('old result')).toBeNull();
    expect(screen.getByLabelText('second').textContent).toBe('second root');
    await act(async () => pending[2].reply(result('fresh result')));
    expect(screen.getByLabelText('first').textContent).toBe('fresh result');
});
