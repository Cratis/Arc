// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { cpSync, mkdirSync } from 'node:fs';
import { it } from 'vitest';
import { givenProject } from './given.js';

const project = givenProject();

it.each([
    { languages: ['en', 'nb'], shouldWarn: true },
    { languages: ['en', 'nb-NO'], shouldWarn: true },
    { languages: ['en', 'nn'], shouldWarn: false },
    { languages: ['en', 'nb', 'no'], shouldWarn: false },
    { languages: ['en', 'nb-NO', 'no'], shouldWarn: false },
    { languages: ['en', 'nb'], aliases: { NO: 'nb' }, shouldWarn: false },
])('checks $languages with aliases $aliases and warns: $shouldWarn', ({ languages, aliases, shouldWarn }) => {
    project.write('localization.json', { languages, default: 'en', aliases });

    const result = project.cli('check');

    expect(result.status).toBe(0);
    expect(result.stderr.split('\n').some(line => line.startsWith('Warning:') && line.includes('no alias'))).toBe(shouldWarn);
});

it.each([
    { aliases: [] },
    { aliases: { no: 2 } },
    { aliases: { no: 'nb' } },
    { aliases: { 'no*': 'fr' } },
    { aliases: { no: 'fr', NO: 'en' } },
    { aliases: { en: 'fr', fr: 'en' } },
    { $schema: 1 },
])('reports invalid policy options: %j', options => {
    project.write('localization.json', { languages: ['en', 'fr'], default: 'en', ...options });

    expect(project.cli('check').status).toBe(1);
});

it('resolves the public schema from the built package without its sources', () => {
    const installed = 'node_modules/@cratis/arc';
    mkdirSync(project.path(installed), { recursive: true });
    cpSync(new URL('../../../package.json', import.meta.url), project.path(`${installed}/package.json`));
    cpSync(new URL('../../../dist', import.meta.url), project.path(`${installed}/dist`), { recursive: true });
    const result = project.node('--input-type=module', '--eval', `
        import schema from '@cratis/arc/localization/schema.json' with { type: 'json' };
        console.log(JSON.stringify(schema.required));
    `);

    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual(['languages', 'default']);
});
