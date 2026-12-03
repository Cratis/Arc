// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, describe, expect, it, vi } from 'vitest';
import { createLocale } from '../index.js';

afterEach(() => vi.unstubAllGlobals());

describe('when restoring a language preference', () => {
    it.each([
        { initialLocale: 'fr-FR', saved: 'sv', detect: true, expected: 'fr' },
        { initialLocale: 'de', saved: 'sv', detect: true, expected: 'sv' },
        { initialLocale: undefined, saved: 'de', detect: true, expected: 'nb' },
        { initialLocale: undefined, saved: 'de', detect: false, expected: 'en' },
    ])('selects $expected from the first supported preference', ({ initialLocale, saved, detect, expected }) => {
        vi.stubGlobal('window', { localStorage: { getItem: () => saved }, navigator: { languages: ['nb-NO'] } });
        const locale = createLocale({ supported: ['en', 'fr', 'sv', 'nb'], initialLocale, storageKey: 'language', detectBrowserLanguage: detect });
        expect(locale.getSnapshot().locale).toBe(expected);
    });

    it.each([{ protocol: 'http:', secure: '' }, { protocol: 'https:', secure: '; Secure' }])(
        'remembers the matched tag in the ASP.NET culture cookie on $protocol', async ({ protocol, secure }) => {
            let cookie = '.AspNetCore.Culture=c%3Dfr%7Cuic%3Dfr';
            vi.stubGlobal('window', { document: {
                location: { protocol },
                get cookie() { return cookie; },
                set cookie(value: string) { cookie = value; },
            } });
            const locale = createLocale({ supported: ['en', 'fr'], cookie: true });

            expect(locale.getSnapshot().locale).toBe('fr');
            expect(await locale.setLanguage('en-US')).toBe(true);
            expect(cookie).toBe(`.AspNetCore.Culture=c%3Den%7Cuic%3Den; Path=/; SameSite=Lax; Max-Age=31536000${secure}`);
        },
    );
});
