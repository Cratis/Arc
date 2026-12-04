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

const noAlias = { no: 'nb' };
it.each([
    { frontend: noAlias, server: {} },
    { frontend: {}, server: noAlias },
    { frontend: noAlias, server: { no: 'en' } },
])('rejects different frontend ($frontend) and server ($server) alias policies', ({ frontend, server }) => {
    project.write('localization.json', { languages: ['en', 'nb'], default: 'en', aliases: frontend });
    writeServer(['en', 'nb'], 'en', server);

    const result = project.cli('check', '--server', file);

    expect(result.status).toBe(1);
    expect(result.stderr).toContain('alias no');
});

it('does not inspect backend settings without --server', () => {
    project.write(file, { Cratis: { Arc: { Localization: { SupportedUICultures: [] } } } });

    expect(project.cli('check').status).toBe(0);
    expect(project.cli('check', '--server', file).status).toBe(1);
});
