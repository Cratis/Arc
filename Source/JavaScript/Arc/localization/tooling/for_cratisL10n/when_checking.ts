// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { english, givenProject, people, title, writePack } from './given.js';

const project = givenProject();

it.each([
    ['renamed argument', 'hours', { [people]: '{count, plural, other {# avec {group}}}' }, people],
    ['removed argument', 'hours', { [people]: '{count} personnes' }, people],
    ['added argument', 'hours', { [people]: '{count} personnes avec {team} et {group}' }, people],
    ['narrowed type', 'hours', { [people]: '{count} personnes avec {team, number}' }, people],
    ['changed type', 'hours', { [people]: '{count, select, other {Avec {team}}}' }, people],
    ['plural without other', 'hours', { [people]: '{count, plural, one {Une personne}}' }, people],
    ['select without other', 'hours', { [people]: '{count, select, yes {Avec {team}}}' }, people],
    ['malformed ICU', 'hours', { [title]: '{' }, title],
    ['obsolete ID', 'hours', { 'app.hours.obsolete': 'Heures' }, 'app.hours.obsolete'],
    ['renamed override', 'overrides', { 'arc.validation.notFound': 'Introuvable' }, 'arc.validation.notFound'],
])('rejects %s', (_scenario, file, messages, id) => {
    project.write(`locales/fr/${file}.json`, messages);
    const result = project.cli('check');
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(id);
});

it.each(['{count}', '{count, number}'])('accepts a numeric placeholder written as %s instead of a plural', count => {
    project.write('locales/fr/hours.json', { [title]: 'Heures', [people]: `${count} personnes avec {team}` });
    expect(project.cli('check').status).toBe(0);
});

it('prints all independent validation errors and warnings from one check', () => {
    expect(project.cli('export').status).toBe(0);
    project.write('Features/Hours/messages.en.json', { ...english, [title]: 'Updated title' });
    project.write('locales/fr/hours.json', { [title]: '{', [people]: '{number} personnes avec {team}' });
    project.write('locales/fr/overrides.json', { 'arc.validation.notFound': 'Introuvable' });
    const result = project.cli('check');
    expect(result.status).toBe(1);
    const errors = result.stderr.split('\n').filter(line => line.startsWith('Error:'));
    expect(errors).toHaveLength(3);
    expect(errors.join('\n')).toContain(title);
    expect(errors.join('\n')).toContain(people);
    expect(errors.join('\n')).toContain('arc.validation.notFound');
    expect(result.stderr).toMatch(/Warning: .*revision mismatch/);
});

it('warns about old exchange templates and partial translations without rejecting locale-specific plural branches', () => {
    expect(project.cli('export').status).toBe(0);
    project.write('Features/Hours/messages.en.json', { ...english, [title]: 'Updated title' });
    project.write('locales/fr/hours.json', { [people]: '{count, plural, one {Une personne} many {# personnes avec {team}} other {# personnes avec {team}}}' });
    const result = project.cli('check');
    expect(result.status).toBe(0);
    expect(result.stderr).toMatch(/Warning: .*revision mismatch/);
    expect(result.stderr).toMatch(/Warning: .*app\.hours\.title/);
});

it('warns instead of rejecting an override if the platform templates cannot be resolved', () => {
    project.write('locales/fr/overrides.json', { 'components.dialog.cancel': 'Annuler' });
    const result = project.cli('check');
    expect(result.status).toBe(0);
    expect(result.stderr).toMatch(/Warning: .*@cratis\/components.*skipping/);
});

it.each([['components.dialog.cancel', 0], ['components.dialog.renamed', 1]])('checks %s against the installed Components templates', (id, code) => {
    project.write('node_modules/@cratis/components/package.json', { name: '@cratis/components', exports: './index.js' });
    project.write('node_modules/@cratis/components/localization/locales/en/dialog.json', { 'components.dialog.cancel': 'Cancel' });
    project.write('locales/fr/overrides.json', { [id]: 'Annuler' });
    const result = project.cli('check');
    expect(result.status).toBe(code);
    if (code === 1) expect(result.stderr).toContain(id);
});

it.each([['complete', 1], ['partial', 0]])('checks entries in a %s pack', (coverage, code) => {
    const name = writePack(project, 'fr', coverage);
    project.write('package.json', { dependencies: { [name]: '*' } });
    const result = project.cli('check');
    expect(result.status).toBe(code);
    expect(result.stderr).toContain('arc.commands.unauthorized');
    if (code === 0) expect(result.stderr).toMatch(/Warning: .*revision mismatch/);
});

it.each([
    { product: 'components', revision: undefined, code: 0, warns: false },
    { product: 'arc', revision: undefined, code: 1, warns: false },
    { product: 'components', revision: '0', code: 0, warns: false },
    { product: 'arc', revision: '0', code: 0, warns: true },
] as const)('checks a $product pack with revision $revision', ({ product, revision, code, warns }) => {
    const name = writePack(project, 'nb', 'complete', { product, sourceTemplateRevision: revision });
    const installed = `node_modules/@cratis/${product}`;
    project.write('localization.json', { languages: ['en', 'nb'], default: 'en', aliases: { no: 'nb' } });
    project.write('package.json', { dependencies: { [name]: '*' } });
    project.write(`${installed}/package.json`, { name: `@cratis/${product}`, version: '1.0.3' });
    project.write(`${installed}/localization/locales/en/commands.json`, { [`${product}.commands.failed`]: 'Failed' });
    project.write(`${installed}/localization/locales/en/.revision.json`, { sourceTemplateRevision: '1' });

    const result = project.cli('check');

    expect(result.status).toBe(code);
    if (code === 1) expect(result.stderr).toContain(`Error: ${name}:`);
    expect(/Warning: .*revision mismatch/.test(result.stderr)).toBe(warns);
});
