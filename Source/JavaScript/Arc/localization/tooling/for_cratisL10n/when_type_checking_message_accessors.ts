// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import { english, givenProject, title } from './given.js';

const tsc = join(dirname(createRequire(import.meta.url).resolve('typescript/package.json')), 'bin/tsc');
const project = givenProject();
const compilerOptions = {
    strict: true, noEmit: true, skipLibCheck: true, types: [], target: 'ES2022', module: 'ESNext', moduleResolution: 'Bundler',
};
const fixture = (statements: string) => `import { hours_people, m } from '../generated/messages.js';\n${statements}\nexport const text: string = result;\n`;
const call = (expression: string) => fixture(`const result = ${expression};`);
const args = '{ count: number; team: string }';
const variable = (values: string) => fixture(`const values = ${values};\nconst result = m.hours.people(values) + hours_people(values);`);
const fixtures = {
    'valid': call(`m.hours.title() + m.hours.people({ count: 2, team: 'Arc' }) + hours_people({ count: 1, team: 7 })`),
    'valid-variable': variable(`{ count: 2, team: 'Arc' }`),
    'valid-own-member': call('m.hours.title() + m.hours.list.empty()'),
    'valid-union-variable': fixture(`declare const values: ${args} | { count: 1; team: 'Arc' };\nconst result = m.hours.people(values) + hours_people(values);`),
    'valid-message-named-as-inherited-member': fixture(`const key: keyof typeof m.other = 'toString';\nconst result = m.other.toString() + m.other[key]();`),
    'valid-key': fixture(`const key: keyof typeof m.hours = 'title';\nconst result = key;`),
    'unknown-key': call('m.hours.unknown()'),
    'missing-argument': call('m.hours.people()'),
    'missing-value': call('m.hours.people({ count: 2 })'),
    'missing-value-variable': variable('{ count: 2 }'),
    'extra-value': call(`m.hours.people({ count: 2, team: 'Arc', extra: true })`),
    'extra-value-function': call(`hours_people({ count: 2, team: 'Arc', extra: true })`),
    'extra-value-variable': variable(`{ count: 2, team: 'Arc', extra: true }`),
    'extra-value-undefined': call(`m.hours.people({ count: 2, team: 'Arc', extra: undefined })`),
    'extra-value-union-variable': fixture(`declare const values: ${args} | (${args} & { extra: boolean });\nconst result = m.hours.people(values);`),
    'extra-value-union-variable-function': fixture(`declare const values: ${args} | (${args} & { extra: boolean });\nconst result = hours_people(values);`),
    'extra-argument': call('m.hours.title({})'),
    'wrong-type': call(`m.hours.people({ count: 'two', team: 'Arc' })`),
    'wrong-type-variable': variable(`{ count: 'two', team: 'Arc' }`),
    'inherited-member': call('m.hours.toString()'),
    'inherited-member-nested': call('String(m.hours.list.valueOf())'),
    'inherited-member-root': call('m.toString()'),
    'inherited-member-read': fixture('const read = m.hours.toString;\nconst result = String(read);'),
    'inherited-member-read-nested': fixture('const read = m.hours.list.constructor;\nconst result = String(read);'),
    'inherited-member-read-root': fixture('const read = m.valueOf;\nconst result = String(read);'),
    'inherited-member-key': fixture(`const key: keyof typeof m.hours = 'toString';\nconst result = key;`),
    'assigned-member': fixture('m.hours.title = () => "";\nconst result = m.hours.title();'),
};

it('compiles typed calls and rejects unknown keys, inherited members and missing, extra and wrong-typed values', () => {
    project.write('Features/Hours/messages.en.json', { ...english, 'app.hours.list.empty': 'No hours', 'app.other.toString': 'Text' });
    expect(project.cli('build').status).toBe(0);
    project.linkArc();
    const names = Object.keys(fixtures) as (keyof typeof fixtures)[];
    for (const name of names) project.write(`fixtures/${name}.ts`, fixtures[name]);

    project.write('tsconfig.json', { compilerOptions, include: ['fixtures'] });

    const result = project.node(tsc, '--pretty', 'false');
    const rejected = new Set([...result.stdout.matchAll(/^(.+?)\(\d+,\d+\): error/gm)].map(([, file]) => {
        return names.find(name => file.endsWith(`fixtures/${name}.ts`)) ?? file;
    }));

    expect(result.stderr).toBe('');
    expect([...rejected].sort()).toEqual(names.filter(name => !name.startsWith('valid')).sort());
});

it.each([
    { catalog: 'without messages', messages: {} },
    { catalog: 'with only messages without placeholders', messages: { [title]: english[title] } },
    { catalog: 'with placeholders', messages: english },
])('generates a module that compiles under unused-code checks for a catalog $catalog', ({ messages }) => {
    project.write('Features/Hours/messages.en.json', messages);
    expect(project.cli('build').status).toBe(0);
    project.linkArc();
    project.write('tsconfig.json', {
        compilerOptions: { ...compilerOptions, noUnusedLocals: true, noUnusedParameters: true },
        include: ['generated/messages.ts'],
    });

    const result = project.node(tsc, '--pretty', 'false');

    expect(result.stdout).toBe('');
    expect(result.status).toBe(0);
});
