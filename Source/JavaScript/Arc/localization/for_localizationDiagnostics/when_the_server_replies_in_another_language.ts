// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { reportReplyLanguage, setLocalizationDiagnosticsForTesting } from '../localizationDiagnostics.js';

let warn: ReturnType<typeof vi.spyOn>;

beforeEach(() => {
    setLocalizationDiagnosticsForTesting(true);
    warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
});

afterEach(() => {
    warn.mockRestore();
    setLocalizationDiagnosticsForTesting(undefined);
});

const reply = (language?: string) => ({ headers: new Headers(language ? { 'Content-Language': language } : {}) });

describe('when the server replies in another language', () => {
    it('warns once for a language that was not requested', () => {
        reportReplyLanguage({ 'Accept-Language': 'fr' }, reply('en'));

        expect(warn).toHaveBeenCalledTimes(1);
        expect(warn.mock.calls[0][0]).toContain("'fr'");
    });

    it.each([
        ['a regional variant of the request', 'nb', 'nb-NO'],
        ['an exact match', 'fr', 'fr'],
        ['a missing Content-Language', 'fr', undefined],
        ['a preference list', 'fr;q=0.9,en', 'en'],
        ['a wildcard', '*', 'en'],
    ])('does not warn for %s', (_, requested, received) => {
        reportReplyLanguage({ 'Accept-Language': requested }, reply(received));

        expect(warn).not.toHaveBeenCalled();
    });

    it('does not warn when the request sent no language', () => {
        reportReplyLanguage({}, reply('en'));

        expect(warn).not.toHaveBeenCalled();
    });

    it('warns once when the same mismatch repeats', () => {
        reportReplyLanguage({ 'Accept-Language': 'fr' }, reply('en'));
        reportReplyLanguage({ 'Accept-Language': 'FR' }, reply('EN'));

        expect(warn).toHaveBeenCalledTimes(1);
    });

    it('does not warn outside development', () => {
        setLocalizationDiagnosticsForTesting(false);

        reportReplyLanguage({ 'Accept-Language': 'fr' }, reply('en'));

        expect(warn).not.toHaveBeenCalled();
    });
});
