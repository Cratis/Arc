// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { givenProject } from './given.js';

const project = givenProject();
const file = 'appsettings.json';

function writeServer(languages: string[], defaultLocale: string, aliases?: object) {
    project.write(file, {
        Cratis: { Arc: { Localization: { SupportedUICultures: languages, DefaultUICulture: defaultLocale, Aliases: aliases } } },
    });
}

it.each([
    { languages: ['nb-NO'], aliases: { NO: 'nb-NO' } },
    { languages: ['nb-NO'], aliases: { no: 'nb' } },
    { languages: ['nb', 'nb-NO', 'nb-SJ'], aliases: { no: 'nb' } },
])('accepts Bokmål against $languages when both defaults and aliases agree', ({ languages, aliases }) => {
    project.write('localization.json', { languages: ['nb'], default: 'nb', aliases: { no: 'nb' } });
    writeServer(languages, languages[0], aliases);

    expect(project.cli('check', '--server', file).status).toBe(0);
});

it.each([
    { languages: ['en', 'de'], case: 'unmatched' },
    { languages: ['en', 'fr-FR', 'fr-CA'], case: 'ambiguous' },
])('rejects an $case frontend language without using the backend default', ({ languages }) => {
    writeServer(languages, 'en');

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('fr');
});

it.each([
    { frontend: ['en', 'fr'], server: ['en', 'fr'], frontendDefault: 'en', serverDefault: 'fr' },
    { frontend: ['fr-FR', 'fr-CA'], server: ['fr'], frontendDefault: 'fr-FR', serverDefault: 'fr' },
])('rejects defaults that do not resolve to each other', ({ frontend, server, frontendDefault, serverDefault }) => {
    project.write('localization.json', { languages: frontend, default: frontendDefault });
    writeServer(server, serverDefault);

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('DefaultUICulture');
});

it.each([['en', 'EN'], ['nb-NO', 'nb-no']])('rejects server default %s with nonmatching casing %s', (tag, defaultLocale) => {
    project.write('localization.json', { languages: [tag], default: tag });
    writeServer([tag], defaultLocale);

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('DefaultUICulture');
});

it.each([
    { frontend: ['en', 'fr'], server: ['en', 'FR'] },
    { frontend: ['en', 'nb-NO'], server: ['en', 'nb-no'] },
    { frontend: ['en', 'zh-Hant'], server: ['en', 'zh-hant'] },
])('rejects noncanonical server culture $server.1 even when the defaults agree', ({ frontend, server }) => {
    project.write('localization.json', { languages: frontend, default: 'en' });
    writeServer(server, 'en');

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('SupportedUICultures');
});

it.each(['en-US-POSIX', 'ca-ES-valencia'])('accepts server culture %s whose variant casing comes from the runtime', tag => {
    project.write('localization.json', { languages: ['en'], default: 'en' });
    writeServer(['en', tag], 'en');

    expect(project.cli('check', '--server', file).status).toBe(0);
});

it.each(['nb', 'nb-NO'])('allows a server-only alias when %s has no frontend match', tag => {
    project.write('localization.json', { languages: ['en'], default: 'en' });
    writeServer(['en', tag], 'en', { no: tag });

    expect(project.cli('check', '--server', file).status).toBe(0);
});

const noAlias = { no: 'nb' };
it.each([
    { frontend: noAlias, server: {}, diagnostic: 'server settings' },
    { frontend: {}, server: noAlias, diagnostic: 'localization.json' },
    { frontend: noAlias, server: { no: 'en' }, diagnostic: 'does not match' },
])('diagnoses alias differences ($diagnostic)', ({ frontend, server, diagnostic }) => {
    project.write('localization.json', { languages: ['en', 'nb'], default: 'en', aliases: frontend });
    writeServer(['en', 'nb'], 'en', server);

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    const aliasError = result.stderr.split('\n').find(line => line.includes('alias no'));
    expect(aliasError).toContain(diagnostic);
});

it.each([
    ['a flattened section', `
        "Cratis:Arc:Localization": {
            "SupportedUICultures": ["en", "nb-NO",],
            "DefaultUICulture": "en",
            "Aliases": { "no": "nb-NO", },
        },
    `],
    ['flattened leaves with mixed casing', `
        "cratis:ARC:localization:SupportedUICultures:0": "en",
        "CRATIS:arc:Localization:SupportedUICultures:1": "nb-NO",
        "Cratis:Arc:Localization:DefaultUICulture": "en",
        "Cratis": { "Arc": { "Localization:Aliases:NO": "nb-NO" } },
    `],
])('reads JSONC appsettings containing %s', (_description, settings) => {
    project.write('localization.json', { languages: ['en', 'nb'], default: 'en', aliases: noAlias });
    project.write(file, `{
        // Text that resembles a comment or a trailing comma is still a string.
        "Unrelated": ${JSON.stringify('literal "//" /* text */, ]')},
        /* Localization policy */
        ${settings}
    }`);

    expect(project.cli('check', '--server', file).status).toBe(0);
});

it('rejects malformed appsettings even if the policy itself is readable', () => {
    project.write(file, '{ "Cratis:Arc:Localization": { "SupportedUICultures": ["en", "fr"], "DefaultUICulture": "en" }, /*');

    expect(project.cli('check', '--server', file).status).toBe(1);
});

it('does not inspect backend settings without --server', () => {
    project.write(file, { Cratis: { Arc: { Localization: { SupportedUICultures: [] } } } });

    expect(project.cli('check').status).toBe(0);
    expect(project.cli('check', '--server', file).status).toBe(1);
});
