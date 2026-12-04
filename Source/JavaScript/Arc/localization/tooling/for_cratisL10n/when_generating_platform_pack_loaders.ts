// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import arc from '../../../package.json' with { type: 'json' };
import { givenProject } from './given.js';

const project = givenProject();
const catalogEntry = new URL(`../../../${arc.exports['./localization/catalog'].import.default}`, import.meta.url).href;
const localeEntry = new URL(`../../../${arc.exports['./localization'].import.default}`, import.meta.url).href;
const componentsMessage = 'components.chat.justNow';
const arcMessage = 'arc.validation.required';
const componentsRange = '~4.0.0';

function installPack(product: 'arc' | 'components', metadata: object, messages: object) {
    const name = `@cratis/${product}.locale.nb`;
    project.write('localization.json', { languages: ['en', 'nb-NO'], default: 'en' });
    project.write('package.json', { type: 'module', dependencies: { [name]: '*' } });
    project.write(`node_modules/${name}/package.json`, { name, type: 'module', exports: { default: './index.js' } });
    project.write(`node_modules/${name}/index.js`, `
export const manifest = ${JSON.stringify({
    product: `@cratis/${product}`, locale: 'nb', catalogFormat: 'icu-mf1', coverage: 'partial', ...metadata,
})};
export default ${JSON.stringify(messages)};
`);
    return name;
}

function installComponents(version: string) {
    project.write('node_modules/@cratis/components/package.json', { name: '@cratis/components', version, exports: './index.js' });
    return installPack('components', { coreRange: componentsRange }, { [componentsMessage]: 'akkurat nå' });
}

function translateWithGeneratedLoaders(product: 'arc' | 'components', id: string, tags: readonly string[]) {
    const result = project.node('--input-type=module', '--eval', `
        import { createCatalogRegistry } from ${JSON.stringify(catalogEntry)};
        import { packLoaders } from './generated/localization-loaders.ts';
        const diagnostics = [];
        const registry = createCatalogRegistry({
            default: 'en',
            catalog: [{ 'components.chat.justNow': 'just now' }, packLoaders.${product}],
            onDiagnostic: diagnostic => diagnostics.push(diagnostic.severity),
        });
        const messages = await Promise.all(${JSON.stringify(tags)}.map(async tag =>
            (await registry.load(tag)).t(${JSON.stringify(id)})));
        console.log(JSON.stringify({ messages, diagnostics }));
    `);
    expect(result.stderr).toBe('');
    expect(result.status).toBe(0);
    return JSON.parse(result.stdout);
}

it('uses the compatible Bokmål Components pack for both Bokmål and its regional variant', () => {
    installComponents('4.0.3');
    expect(project.cli('build').status).toBe(0);

    expect(translateWithGeneratedLoaders('components', componentsMessage, ['nb', 'nb-NO'])).toEqual({
        messages: ['akkurat nå', 'akkurat nå'], diagnostics: [],
    });
});

it.each(['3.9.9', '4.1.0'])('reports and omits a Components pack incompatible with Components %s', version => {
    const name = installComponents(version);
    const build = project.cli('build');
    expect(build.status).toBe(0);
    expect(build.stderr).toContain(name);
    expect(build.stderr).toContain(version);
    expect(build.stderr).toContain(componentsRange);

    expect(translateWithGeneratedLoaders('components', componentsMessage, ['nb-NO'])).toEqual({
        messages: ['just now'], diagnostics: [],
    });
});

const [major, minor] = arc.version.split('.').map(Number);
it.each([
    { preference: 'stored', aliases: { no: 'nb' }, supported: ['en', 'nb'], expected: 'nb' },
    { preference: 'browser', aliases: { no: 'nb' }, supported: ['en', 'nb'], expected: 'nb' },
    { preference: 'stored', aliases: undefined, supported: ['en', 'nb'], expected: 'en' },
    { preference: 'stored', aliases: { no: 'nb' }, supported: ['en', 'nb', 'no'], expected: 'no' },
])('loads $expected for a $preference no preference with $supported and $aliases', ({ preference, aliases, supported, expected }) => {
    const localized = 'En verdi er påkrevd.';
    installPack('arc', { coreRange: `>=${major}.${minor}.0 <${major}.${minor + 1}.0`, sourceTemplateRevision: '1' }, { [arcMessage]: localized });
    project.write('localization.json', { $schema: './node_modules/@cratis/arc/dist/localization/schema.json', languages: supported, default: 'en', aliases });
    expect(project.cli('build').status).toBe(0);

    const result = project.node('--input-type=module', '--eval', `
        import { createLocale } from ${JSON.stringify(localeEntry)};
        import { createCatalogRegistry } from ${JSON.stringify(catalogEntry)};
        import { localizationPolicy, packLoaders } from './generated/localization-loaders.ts';
        const preference = ${JSON.stringify(preference)};
        globalThis.window = {
            localStorage: { getItem: () => preference === 'stored' ? 'no' : null },
            navigator: { languages: preference === 'browser' ? ['no'] : [] },
        };
        const store = createLocale({
            ...localizationPolicy,
            storageKey: 'language',
            detectBrowserLanguage: true,
            catalogRegistry: createCatalogRegistry({ default: localizationPolicy.defaultLocale, catalog: [packLoaders.arc] }),
        });
        await store.ready;
        const { locale, t } = store.getSnapshot();
        console.log(JSON.stringify({ locale, message: t(${JSON.stringify(arcMessage)}) }));
    `);

    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual({ locale: expected, message: expected === 'nb' ? localized : 'A value is required.' });
});

it.each([
    ['malformed', { coreRange: `>=${major}.${minor}.0 <${major}.${minor + 1}.0` }],
    ['out of range', { coreRange: `>=${major}.${minor + 1}.0 <${major}.${minor + 2}.0`, sourceTemplateRevision: '1' }],
])('still refuses a generated loader for an Arc pack that is %s', (_scenario, metadata) => {
    installPack('arc', metadata, { [arcMessage]: 'En verdi er påkrevd.' });
    expect(project.cli('build').status).toBe(0);

    expect(translateWithGeneratedLoaders('arc', arcMessage, ['nb'])).toEqual({
        messages: ['A value is required.'], diagnostics: ['error'],
    });
});
