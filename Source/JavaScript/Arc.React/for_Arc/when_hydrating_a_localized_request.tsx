// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { act, within } from '@testing-library/react';
import { hydrateRoot, type Root } from 'react-dom/client';
import { renderToString } from 'react-dom/server';
import { createLocale } from '@cratis/arc/localization';
import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Arc } from '../Arc.js';
import { useLocale } from '../localization/useLocale.js';

function Greeting() {
    const locale = useLocale();
    return <output>{locale?.t?.('greeting', { name: 'Ada' })}</output>;
}

let root: Root | undefined;
let element: HTMLDivElement | undefined;
afterEach(() => {
    act(() => root?.unmount());
    element?.remove();
    root = undefined;
    window.localStorage.removeItem('hydration-language');
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
});

describe('when hydrating a localized request', () => {
    it.each([
        { saved: undefined, expected: 'Bonjour, Ada', next: 'en-US', matched: 'en', afterChange: 'Hello, Ada' },
        { saved: 'en-US', expected: 'Hello, Ada', next: 'fr-FR', matched: 'fr', afterChange: 'Bonjour, Ada' },
    ])('hydrates without a mismatch and then renders $expected with saved choice $saved', async ({ saved, expected, next, matched, afterChange }) => {
        if (saved) window.localStorage.setItem('hydration-language', saved);
        const preferences = vi.spyOn(window.navigator, 'languages', 'get').mockReturnValue(['en-US']);
        vi.stubGlobal('fetch', vi.fn<typeof fetch>(async () => Response.json({ roles: [], details: {} })));
        const options = {
            supported: ['en', 'fr'], cookie: true, detectBrowserLanguage: true, storageKey: 'hydration-language',
            catalogRegistry: createCatalogRegistry({ default: 'en', catalog: [{
                en: () => ({ greeting: 'Hello, {name}' }),
                fr: () => ({ greeting: 'Bonjour, {name}' }),
            }] }),
        };
        const server = createLocale({ ...options, request: { acceptLanguage: 'fr-FR' } });
        await server.ready;
        const hydration = JSON.parse(JSON.stringify(server.getServerSnapshot()));
        const client = createLocale({ ...options, hydration });
        await client.ready;
        element = document.createElement('div');
        element.innerHTML = renderToString(<Arc locale={server}><Greeting /></Arc>);
        expect(within(element).getByText('Bonjour, Ada')).toBeDefined();
        document.body.appendChild(element);
        const onRecoverableError = vi.fn();

        await act(async () => {
            root = hydrateRoot(element!, <Arc locale={client}><Greeting /></Arc>, { onRecoverableError });
        });
        expect(within(element).getByText(expected)).toBeDefined();
        expect(onRecoverableError).not.toHaveBeenCalled();
        expect(preferences).not.toHaveBeenCalled();

        const writeCookie = vi.spyOn(document, 'cookie', 'set').mockImplementation(() => undefined);
        await act(async () => { await client.setLanguage(next); });
        expect(within(element).getByText(afterChange)).toBeDefined();
        expect(writeCookie).toHaveBeenCalledWith(`.AspNetCore.Culture=c%3D${matched}%7Cuic%3D${matched}; Path=/; SameSite=Lax; Max-Age=31536000`);
    });
});
