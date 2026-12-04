// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { createLocale } from '../index.js';
import { setLocalizationDiagnosticsForTesting } from '../localizationDiagnostics.js';

let warn: ReturnType<typeof vi.spyOn>;

beforeEach(() => {
    warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
});

afterEach(() => {
    warn.mockRestore();
    setLocalizationDiagnosticsForTesting(undefined);
});

describe('when setting an unsupported locale', () => {
    it('warns once with the tag and the supported list and keeps the selection in development', () => {
        setLocalizationDiagnosticsForTesting(true);
        const locale = createLocale({ supported: ['en', 'nb'] });

        locale.setLocale('de');

        expect(warn).toHaveBeenCalledTimes(1);
        expect(warn.mock.calls[0][0]).toContain("'de'");
        expect(warn.mock.calls[0][0]).toContain('en, nb');
        expect(locale.getSnapshot().locale).toBe('en');
    });

    it.each([
        ['an unsupported tag outside development', false, 'de'],
        ['a supported tag in development', true, 'nb'],
    ])('does not warn for %s', (_, development, tag) => {
        setLocalizationDiagnosticsForTesting(development);
        const locale = createLocale({ supported: ['en', 'nb'] });

        locale.setLocale(tag);

        expect(warn).not.toHaveBeenCalled();
    });
});
