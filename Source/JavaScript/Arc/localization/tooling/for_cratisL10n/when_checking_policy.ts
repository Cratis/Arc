// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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

it('resolves the published schema from the consumer project', () => {
    project.linkArc();
    const result = project.node('--input-type=module', '--eval', `
        import schema from '@cratis/arc/localization/schema.json' with { type: 'json' };
        console.log(JSON.stringify(schema.required));
    `);

    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual(['languages', 'default']);
});
