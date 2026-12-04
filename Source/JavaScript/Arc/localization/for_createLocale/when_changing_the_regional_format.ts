// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { createLocale } from '../index.js';
import { setLocalizationDiagnosticsForTesting } from '../localizationDiagnostics.js';

beforeEach(() => setLocalizationDiagnosticsForTesting(false));
afterEach(() => setLocalizationDiagnosticsForTesting(undefined));

describe('when changing the regional format', () => {
    it('changes the format, keeps the language and translator, and notifies once', async () => {
        const catalogRegistry = { load: async () => ({ t: () => 'x' }) } as never;
        const locale = createLocale({ supported: ['en', 'nb'], catalogRegistry });
        await locale.ready;
        const translator = locale.getSnapshot().t;
        const listener = vi.fn();
        locale.subscribe(listener);

        locale.setFormatLocale('nb-NO');

        expect(locale.getSnapshot()).toMatchObject({ locale: 'en', formatLocale: 'nb-NO' });
        expect(locale.getSnapshot().t).toBe(translator);
        expect(listener).toHaveBeenCalledTimes(1);
    });

    it('does not notify when the format is unchanged', () => {
        const locale = createLocale({ supported: ['en', 'nb'], formatLocale: 'nb-NO' });
        const listener = vi.fn();
        locale.subscribe(listener);

        locale.setFormatLocale('nb-no');

        expect(listener).not.toHaveBeenCalled();
    });

    it('follows the language again for undefined', () => {
        const locale = createLocale({ supported: ['en', 'nb'] });
        locale.setFormatLocale('nb-NO');

        locale.setFormatLocale(undefined);
        locale.setLocale('nb');

        expect(locale.getSnapshot().formatLocale).toBe('nb');
    });

    it('keeps the format when the language changes later', () => {
        const locale = createLocale({ supported: ['en', 'nb'] });
        locale.setFormatLocale('en-GB');

        locale.setLocale('nb');

        expect(locale.getSnapshot()).toMatchObject({ locale: 'nb', formatLocale: 'en-GB' });
    });

    it('ignores an invalid tag', () => {
        const locale = createLocale({ supported: ['en'] });
        const before = locale.getSnapshot();

        locale.setFormatLocale('not a tag');

        expect(locale.getSnapshot()).toBe(before);
    });
});
