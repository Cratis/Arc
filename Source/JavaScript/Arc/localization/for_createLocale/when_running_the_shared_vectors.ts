// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readdirSync, readFileSync } from 'node:fs';
import { afterEach, expect, it, vi } from 'vitest';
import { createLocale } from '../createLocale.js';

type LocaleCase = ConcreteTagCase | { readonly category: 'accept-language' | 'stream' | 'cookie' | 'response-headers'; };

interface ConcreteTagCase {
    readonly category: 'tag';
    readonly id: string;
    readonly languages: string[];
    readonly default: string;
    readonly expect: string;
    readonly tag: string;
    readonly aliases?: Readonly<Record<string, string>>;
}

const root = new URL('../../../../../Specifications/localization/v1/', import.meta.url);
const cases = readdirSync(root).filter(file => file.endsWith('.json')).sort()
    .flatMap(file => JSON.parse(readFileSync(new URL(file, root), 'utf8')) as LocaleCase[])
    .filter((spec): spec is ConcreteTagCase => spec.category === 'tag');

if (cases.length === 0) throw new Error('No concrete localization vectors found.');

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
