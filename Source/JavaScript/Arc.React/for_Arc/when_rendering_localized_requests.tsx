// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// @vitest-environment node

import React, { useContext } from 'react';
import { renderToString } from 'react-dom/server';
import { Globals } from '@cratis/arc';
import { IdentityProvider, IIdentityProvider } from '@cratis/arc/identity';
import type { Constructor } from '@cratis/fundamentals';
import { createLocale, type LocaleRequest } from '@cratis/arc/localization';
import { IQueryProvider, QueryProvider } from '@cratis/arc/queries';
import { container } from 'tsyringe';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Arc } from '../Arc.js';
import { ArcContext } from '../ArcContext.js';
import { useLocale } from '../localization/useLocale.js';
import { FakeQuery } from '../queries/for_useQuery/FakeQuery.js';

const origin = 'https://example.test';
const options = { supported: ['en', 'fr', 'nb'], cookie: true };

function Selection() {
    return <output>{useLocale()?.locale}</output>;
}

afterEach(() => vi.unstubAllGlobals());

describe('when rendering localized requests without a DOM', () => {
    it('keeps the provider and headers of every root and request independent', async () => {
        const globals = { ...Globals };
        const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [] }));
        vi.stubGlobal('fetch', fetch);
        const pending: Promise<unknown>[] = [];

        function RequestQuery() {
            const provider = useContext(ArcContext).container!.resolve(QueryProvider);
            pending.push(provider.get(FakeQuery).perform());
            return <Selection />;
        }

        const root = (id: string, request: LocaleRequest) => (
            <Arc origin={origin} locale={{ ...options, request }} httpHeadersCallback={() => ({ 'X-Root': id })}>
                <RequestQuery />
            </Arc>
        );
        const first = root('first', { cookieHeader: '.AspNetCore.Culture=c=fr|uic=fr', acceptLanguage: 'nb' });
        const second = root('second', { acceptLanguage: 'nb-NO, fr;q=0.6' });
        expect(renderToString(<>{first}{second}</>)).toContain('<output>fr</output><output>nb</output>');
        expect(renderToString(root('next request', {}))).toContain('<output>en</output>');
        await Promise.all(pending);

        expect(fetch.mock.calls.map(([, init]) => {
            const headers = new Headers(init?.headers);
            return [headers.get('X-Root'), headers.get('Accept-Language')];
        })).toEqual([['first', 'fr'], ['second', 'nb'], ['next request', 'en']]);
        expect(Globals).toEqual(globals);
    });

    it('does not share a cached identity between the request containers', async () => {
        const fetch = vi.fn<typeof globalThis.fetch>(async (_url, init) => {
            const headers = new Headers(init?.headers);
            return Response.json({ id: headers.get('X-Root'), name: headers.get('Accept-Language'), roles: [], details: {} });
        });
        vi.stubGlobal('fetch', fetch);
        const pending: Promise<{ id: string; name: string }>[] = [];

        function RequestIdentity() {
            const scope = useContext(ArcContext).container!;
            const provider = scope.resolve(IdentityProvider);
            expect(provider).toBeInstanceOf(IdentityProvider);
            expect(scope.resolve(IIdentityProvider as Constructor<IIdentityProvider>)).toBe(provider);
            pending.push(provider.getCurrent());
            return <Selection />;
        }

        for (const [id, language] of [['first', 'fr'], ['second', 'nb']]) {
            renderToString(
                <Arc origin={origin} locale={{ ...options, request: { acceptLanguage: language } }} httpHeadersCallback={() => ({ 'X-Root': id })}>
                    <RequestIdentity />
                </Arc>,
            );
        }
        expect(await Promise.all(pending)).toMatchObject([{ id: 'first', name: 'fr' }, { id: 'second', name: 'nb' }]);
        expect(fetch).toHaveBeenCalledTimes(2);
    });

    it.each([
        'uic=fr',
        'c=fr|uic=%Q',
        'c=fr|uic=fr; .AspNetCore.Culture=c=en|uic=en',
        'c=fr|uic=fr, .AspNetCore.Culture=c=en|uic=en',
        'c=de|uic=de',
    ])('falls back to the negotiated header for an invalid culture cookie value (%s)', value => {
        const locale = createLocale({ ...options, request: {
            cookieHeader: `.AspNetCore.Culture=${value}`, acceptLanguage: 'fr;q=0.2, nb;q=0.8',
        } });
        expect(renderToString(<Arc locale={locale}><Selection /></Arc>)).toContain('<output>nb</output>');
        expect(JSON.parse(JSON.stringify(locale.getServerSnapshot())).locale).toBe('nb');
    });
});

describe('when rendering an Arc root without a locale in Node', () => {
    it('configures the global transport, query provider, and identity fallback', async () => {
        const globals = { ...Globals };
        const identity = {
            origin: IdentityProvider.origin,
            apiBasePath: IdentityProvider.apiBasePath,
            headers: IdentityProvider.httpHeadersCallback,
        };
        const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [] }));
        vi.stubGlobal('fetch', fetch);
        const apiBasePath = '/legacy';
        const httpHeadersCallback = () => ({ 'X-Root': 'unscoped' });

        try {
            renderToString(<Arc origin={origin} apiBasePath={apiBasePath} httpHeadersCallback={httpHeadersCallback} />);

            expect(Globals).toMatchObject({ origin, apiBasePath, httpHeadersCallback });
            expect(IdentityProvider.origin).toBe(origin);
            expect(IdentityProvider.apiBasePath).toBe(apiBasePath);
            expect(IdentityProvider.httpHeadersCallback).toBe(httpHeadersCallback);
            const provider = container.resolve(IQueryProvider as Constructor<IQueryProvider>);
            await provider.get(FakeQuery).perform();
            const [[url, init]] = fetch.mock.calls;
            expect(String(url)).toBe(`${origin}${apiBasePath}/api/fake-query`);
            expect(new Headers(init?.headers).get('X-Root')).toBe('unscoped');
        } finally {
            Object.assign(Globals, globals);
            IdentityProvider.setOrigin(identity.origin);
            IdentityProvider.setApiBasePath(identity.apiBasePath);
            IdentityProvider.httpHeadersCallback = identity.headers;
        }
    });
});
