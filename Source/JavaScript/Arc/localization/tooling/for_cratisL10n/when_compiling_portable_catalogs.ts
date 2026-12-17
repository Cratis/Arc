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

it('compiles an extension-bearing default to the catalog the .NET reader loads', () => {
    project.write('localization.json', { languages: ['en-u-nu-latn', 'nb'], default: 'en-u-nu-latn' });
    project.write('locales/nb/hours.json', { [title]: 'Timer' });
    writePack(project, 'nb');
    project.write('locales/fr/hours.json', { [title]: 'Heures' });
    expect(project.cli('build', '--catalog-output', 'portable.json').status).toBe(0);
    expect(JSON.parse(project.read('portable.json'))).toEqual(JSON.parse(readFileSync(new URL('portable-project.json', fixtures), 'utf8')));
});

it('writes base tags and keeps an extended directory ahead of its base', () => {
    project.write('localization.json', { languages: ['en', 'nb-u-nu-latn'], default: 'nb-u-nu-latn' });
    project.write('locales/nb/hours.json', { [title]: 'Timer' });
    project.write('locales/nb-u-nu-latn/hours.json', { [title]: 'Timer (latn)' });
    expect(project.cli('build', '--catalog-output', 'portable.json').status).toBe(0);
    const artifact = JSON.parse(project.read('portable.json')) as {
        defaultLocale: string;
        profiles: Record<string, unknown>;
        layers: { locale: string; messages: Record<string, unknown> }[];
    };
    expect(artifact.defaultLocale).toBe('nb');
    expect(Object.keys(artifact.profiles)).toEqual(['en', 'nb']);
    expect(artifact.layers.every(layer => layer.locale === 'en' || layer.locale === 'nb')).toBe(true);
    expect(artifact.layers.filter(layer => layer.locale === 'nb').map(layer => layer.messages[title]))
        .toEqual([portableMessage('Timer', title), portableMessage('Timer (latn)', title)]);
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

it('accepts 24 nested branches and rejects the 25th with its source location', () => {
    const write = (depth: number) => project.write('Features/Hours/messages.en.json', { [title]: '{n, select, other {'.repeat(depth) + 'ok' + '}}'.repeat(depth) });
    write(24);
    expect(project.cli('build', '--catalog-output', 'portable.json').status).toBe(0);
    write(25);
    const result = project.cli('build', '--catalog-output', 'portable.json');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(`Features/Hours/messages.en.json: ${title}`);
});

it('measures the emitted UTF-8 bytes before replacing an existing catalog', () => {
    const write = (text: string) => project.write('Features/Hours/messages.en.json', { [title]: text });
    const build = () => project.cli('build', '--catalog-output', 'portable.json');
    write('x');
    expect(build().status).toBe(0);
    const remaining = 1048576 - Buffer.byteLength(project.read('portable.json'));
    const exact = 'x' + 'é'.repeat(Math.floor(remaining / 2)) + 'x'.repeat(remaining % 2);
    write(exact);
    expect(build().status).toBe(0);
    const accepted = project.read('portable.json');
    expect(Buffer.byteLength(accepted)).toBe(1048576);
    write(exact + 'x');
    const rejected = build();
    expect(rejected.status).toBe(1);
    expect(rejected.stderr).toContain(`Features/Hours/messages.en.json: ${title}`);
    expect(project.read('portable.json')).toBe(accepted);
});

it.each(['=01', '=+1', '=-0', '=1.0', '=9007199254740992', '=1'])('rejects noncanonical or duplicate exact selector %s', key => {
    project.write('Features/Hours/messages.en.json', { [title]: `{n, plural, =1 {first} ${key} {second} other {ok}}` });
    const result = project.cli('build', '--catalog-output', 'portable.json');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(`Features/Hours/messages.en.json: ${title}`);
});
