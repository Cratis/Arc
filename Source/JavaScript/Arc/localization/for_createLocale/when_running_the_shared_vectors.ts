// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, expect, it, vi } from 'vitest';
import { createLocale } from '../createLocale.js';
import { sharedCases } from '../for_sharedVectors/sharedVectors.js';

interface ConcreteTagCase {
    readonly category: 'tag';
    readonly id: string;
    readonly languages: string[];
    readonly default: string;
    readonly expect: string;
    readonly tag: string;
    readonly aliases?: Readonly<Record<string, string>>;
}

const cases = sharedCases<ConcreteTagCase>('tag');

afterEach(() => vi.unstubAllGlobals());

it.each(cases)('should detect the expected browser language for $id', spec => {
    vi.stubGlobal('window', { navigator: { languages: [spec.tag] } });

    const locale = createLocale({
        supported: spec.languages,
        defaultLocale: spec.default,
        aliases: spec.aliases,
        detectBrowserLanguage: true
    });

    expect(locale.getSnapshot().locale).toBe(spec.expect);
});

it.each(cases)('should match a selected language for $id', spec => {
    const locale = createLocale({ supported: spec.languages, defaultLocale: spec.default, aliases: spec.aliases });

    locale.setLocale(spec.tag);

    expect(locale.getSnapshot().locale).toBe(spec.expect);
});
