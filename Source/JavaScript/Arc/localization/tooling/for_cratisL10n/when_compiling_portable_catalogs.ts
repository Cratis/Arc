// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { readFileSync } from 'node:fs';
import { expect, it } from 'vitest';
import { sharedCases } from '../../for_sharedVectors/sharedVectors.js';
import validation from '../../locales/en/validation.json' with { type: 'json' };
import { portableMessage } from '../portableMessage.js';
import { givenProject, title, writePack } from './given.js';
import { compileVectors, type PortableCase } from './portableFixtures.js';

const project = givenProject();
const fixtures = new URL('../../../../../DotNET/Arc.Core.Specs/Localization/for_MessageCatalog/', import.meta.url);

it('compiles the same portable inputs consumed by the native conformance suite', () => {
    const vectors = [...sharedCases<PortableCase>('catalog'), ...sharedCases<PortableCase>('message')];
    expect(vectors.every(spec => typeof spec.id === 'string' && spec.id.length > 0)).toBe(true);
    expect(compileVectors(vectors, validation)).toEqual(JSON.parse(readFileSync(new URL('portable-vectors.json', fixtures), 'utf8')));
});

it('compiles only configured app layers and built-in English from a project', () => {
    project.write('localization.json', { languages: ['en', 'nb'], default: 'en' });
    project.write('locales/nb/hours.json', { [title]: 'Timer' });
    writePack(project, 'nb');
    project.write('locales/fr/hours.json', { [title]: 'Heures' });
    expect(project.cli('build', '--catalog-output', 'portable.json').status).toBe(0);
    expect(JSON.parse(project.read('portable.json'))).toEqual(JSON.parse(readFileSync(new URL('portable-project.json', fixtures), 'utf8')));
});

it.each([
    ['locales/fr/hours.json', { [title]: '{wrong}' }],
    ['locales/fr/hours.json', { 'app.hours.unknown': 'Unknown' }],
    ['locales/fr/overrides.json', { 'arc.unknown.key': 'Unknown' }],
    ['Features/Hours/messages.en.json', { [title]: '{n, number, percent}' }],
] as const)('rejects invalid authoring in %s', (file, dictionary) => {
    project.write(file, dictionary);
    const result = project.cli('build', '--catalog-output', 'portable.json');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(file);
});

it.each(['{x, date}', '{x, time}', '{x, number, percent}', '{x, selectordinal, other {#}}', '{x, plural, offset:1 other {#}}'])(
    'declines unsupported portable syntax: %s', message => expect(() => portableMessage(message, 'file: key')).toThrow(),
);
