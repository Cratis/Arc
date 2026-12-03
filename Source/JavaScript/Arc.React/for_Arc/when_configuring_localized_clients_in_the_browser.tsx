// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { renderToString } from 'react-dom/server';
import { Globals } from '@cratis/arc';
import { IdentityProvider } from '@cratis/arc/identity';
import { createLocale } from '@cratis/arc/localization';
import type { Constructor } from '@cratis/fundamentals';
import { IQueryProvider } from '@cratis/arc/queries';
import { container } from 'tsyringe';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Arc } from '../Arc.js';
import { useCommand } from '../commands/useCommand.js';
import { ConfiguredCommand } from '../commands/for_useCommand/ConfiguredCommand.js';
import { useQuery } from '../queries/useQuery.js';
import { FakeQuery } from '../queries/for_useQuery/FakeQuery.js';

const originalGlobals = { ...Globals };
const originalIdentity = {
    origin: IdentityProvider.origin,
    apiBasePath: IdentityProvider.apiBasePath,
    headers: IdentityProvider.httpHeadersCallback,
};
const origin = 'https://example.test';

afterEach(() => {
    cleanup();
    Object.assign(Globals, originalGlobals, { locale: originalGlobals.locale });
    IdentityProvider.setOrigin(originalIdentity.origin);
    IdentityProvider.setApiBasePath(originalIdentity.apiBasePath);
    IdentityProvider.httpHeadersCallback = originalIdentity.headers;
    vi.unstubAllGlobals();
});

function mockRequests() {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({
        id: 'ada', name: 'Ada', roles: [], details: {}, data: [],
        isSuccess: true, isValid: true, isAuthorized: true, validationResults: [],
    }));
    vi.stubGlobal('fetch', fetch);
    return () => fetch.mock.calls.map(([url, init]) => {
        const headers = new Headers(init?.headers);
        return [String(url), headers.get('X-Root'), headers.get('Accept-Language')];
    });
}

function HookClients({ label }: { label: string }) {
    useQuery(FakeQuery);
    const [command] = useCommand(ConfiguredCommand, { name: 'Ada' });
    return <button onClick={() => void command.execute()}>{label}</button>;
}

describe('when configuring localized clients in the browser', () => {
    it('keeps the global transport available to unscoped clients without changing its locale', async () => {
        const requests = mockRequests();
        const fallback = createLocale({ defaultLocale: 'en' });
        Globals.locale = fallback;
        render(
            <Arc origin={origin} apiBasePath="/client" locale={{ defaultLocale: 'fr' }} httpHeadersCallback={() => ({ 'X-Root': 'browser' })} />,
        );
        await new ConfiguredCommand().execute();
        await IdentityProvider.getCurrent();
        await container.resolve(IQueryProvider as Constructor<IQueryProvider>).get(FakeQuery).perform();

        expect(requests()).toEqual(expect.arrayContaining([
            [`${origin}/client/save`, 'browser', 'en'],
            [`${origin}/client/.cratis/me`, 'browser', null],
            [`${origin}/client/api/fake-query`, 'browser', 'en'],
        ]));
        expect(Globals.locale).toBe(fallback);
    });

    it('keeps useCommand and useQuery headers and language local to each root', async () => {
        const requests = mockRequests();
        const locale = Globals.locale;
        render(<>
            <Arc origin={origin} apiBasePath="/first" locale={{ defaultLocale: 'en' }} httpHeadersCallback={() => ({ 'X-Root': 'first' })}>
                <HookClients label="Save first" />
            </Arc>
            <Arc origin={origin} apiBasePath="/second" locale={{ defaultLocale: 'nb' }} httpHeadersCallback={() => ({ 'X-Root': 'second' })}>
                <HookClients label="Save second" />
            </Arc>
        </>);
        await waitFor(() => expect(requests().filter(([url]) => url?.endsWith('/api/fake-query'))).toEqual([
            [`${origin}/first/api/fake-query`, 'first', 'en'],
            [`${origin}/second/api/fake-query`, 'second', 'nb'],
        ]));
        fireEvent.click(screen.getByRole('button', { name: 'Save first' }));
        fireEvent.click(screen.getByRole('button', { name: 'Save second' }));
        await waitFor(() => expect(requests().filter(([url]) => url?.endsWith('/save'))).toEqual([
            [`${origin}/first/save`, 'first', 'en'],
            [`${origin}/second/save`, 'second', 'nb'],
        ]));
        expect(Globals.locale).toBe(locale);
    });

    const requestOptions = { defaultLocale: 'fr', request: {} };
    it.each([
        { label: 'options', locale: requestOptions },
        { label: 'store', locale: createLocale(requestOptions) },
    ])('does not change the browser fallback when rendering a request from $label', ({ locale }) => {
        const renderGlobal = () => ({ 'X-Root': 'global' });
        Globals.origin = origin;
        Globals.httpHeadersCallback = renderGlobal;
        IdentityProvider.setOrigin(origin);
        IdentityProvider.setHttpHeadersCallback(renderGlobal);
        renderToString(<Arc origin="https://request.test" locale={locale} />);

        expect(Globals.origin).toBe(origin);
        expect(Globals.httpHeadersCallback).toBe(renderGlobal);
        expect(IdentityProvider.origin).toBe(origin);
        expect(IdentityProvider.httpHeadersCallback).toBe(renderGlobal);
    });
});
