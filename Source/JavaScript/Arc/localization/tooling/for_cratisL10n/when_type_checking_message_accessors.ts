// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { givenProject } from './given.js';

const tsc = join(dirname(createRequire(import.meta.url).resolve('typescript/package.json')), 'bin/tsc');
const project = givenProject();
const call = (expression: string) => `import { hours_people, m } from '../generated/messages.js';\nexport const text: string = ${expression};\n`;
const fixtures = {
    'valid': call(`m.hours.title() + m.hours.people({ count: 2, team: 'Arc' }) + hours_people({ count: 1, team: 7 })`),
    'unknown-key': call('m.hours.unknown()'),
    'missing-argument': call('m.hours.people()'),
    'missing-value': call('m.hours.people({ count: 2 })'),
    'extra-value': call(`m.hours.people({ count: 2, team: 'Arc', extra: true })`),
    'extra-argument': call('m.hours.title({})'),
    'wrong-type': call(`m.hours.people({ count: 'two', team: 'Arc' })`),
};

it('compiles typed calls and rejects an unknown key and missing, extra and wrong-typed values', () => {
    expect(project.cli('build').status).toBe(0);
    project.linkArc();
    const names = Object.keys(fixtures) as (keyof typeof fixtures)[];
    for (const name of names) project.write(`fixtures/${name}.ts`, fixtures[name]);

    project.write('tsconfig.json', {
        compilerOptions: {
            strict: true, noEmit: true, skipLibCheck: true, types: [], target: 'ES2022', module: 'ESNext', moduleResolution: 'Bundler',
        },
        include: ['fixtures'],
    });

    const result = project.node(tsc, '--pretty', 'false');
    const rejected = new Set([...result.stdout.matchAll(/^(.+?)\(\d+,\d+\): error/gm)].map(([, file]) => {
        return names.find(name => file.endsWith(`fixtures/${name}.ts`)) ?? file;
    }));

    expect(result.stderr).toBe('');
    expect([...rejected].sort()).toEqual(names.filter(name => name !== 'valid').sort());
});
