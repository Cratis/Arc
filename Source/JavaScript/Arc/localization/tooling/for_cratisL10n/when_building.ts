// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { existsSync, unlinkSync } from 'node:fs';
import { english, givenProject, people, title, writePack } from './given.js';

const project = givenProject();

it('only loads the requested route and ignores exported English templates', () => {
    project.write('Features/Other/messages.en.json', { 'app.other.title': 'Other' });
    project.write('locales/fr/hours.json', { [title]: 'Heures' });
    project.write('locales/fr/other.json', { 'app.other.title': 'Autre' });
    project.write('locales/en/hours.json', { [title]: 'Not the English source' });
    expect(project.cli('build').status).toBe(0);
    unlinkSync(project.path('Features/Other/messages.en.json'));
    unlinkSync(project.path('locales/fr/other.json'));

    const result = project.node('--input-type=module', '--eval', `
        import { catalogLoaders } from './generated/localization-loaders.ts';
        console.log(JSON.stringify([
            await catalogLoaders.hours.en(),
            await catalogLoaders.hours.fr(),
            Object.hasOwn(catalogLoaders, '../other'),
            Object.hasOwn(catalogLoaders.hours, '../../fr')
        ]));
    `);
    expect(result.stderr).toBe('');
    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual([english, { [title]: 'Heures' }, false, false]);
});

it('discovers only installed direct dependencies for a configured tag or its parent', () => {
    project.write('localization.json', { languages: ['en', 'nb-NO', 'fr', 'de'], default: 'en' });
    const parent = writePack(project, 'nb');
    const notDirect = writePack(project, 'fr');
    const notConfigured = writePack(project, 'es');
    project.write('package.json', {
        dependencies: { [parent]: '*', [notConfigured]: '*', '@cratis/arc.locale.de': '*' },
        devDependencies: { [notDirect]: '*' },
    });
    const build = project.cli('build');
    expect(build.status).toBe(0);
    expect(build.stderr).toMatch(/de:.*English fallback/);
    const result = project.node('--input-type=module', '--eval', `
        import { packLoaders } from './generated/localization-loaders.ts';
        console.log(JSON.stringify([Object.keys(packLoaders.arc), await packLoaders.arc.nb()]));
    `);
    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual([['nb'], {
        manifest: expect.objectContaining({ locale: 'nb' }), messages: { 'arc.commands.failed': 'Translated' },
    }]);
});

it('emits stable message and parameter types for nested named, numeric and select arguments', () => {
    const variant = 'app.hours.action';
    project.write('Features/Hours/messages.en.json', { ...english, [variant]: '{action, select, other {{total, number}}}' });
    project.write('localization.json', { languages: ['en'], default: 'en', generatedDir: 'client/generated-localization' });
    expect(project.cli('build').status).toBe(0);
    const target = 'client/generated-localization/localization-types.ts';
    const generated = project.read(target);
    expect(existsSync(project.path('locales/en'))).toBe(false);
    expect(generated).toContain(`"${people}": { readonly "count": number; readonly "team": string | number | boolean }`);
    expect(generated).toContain(`"${variant}": { readonly "action": string; readonly "total": number }`);
    project.write('Features/Hours/messages.en.json', { [variant]: '{action, select, other {{total, number}}}', [people]: english[people], [title]: english[title] });
    expect(project.cli('build').status).toBe(0);
    expect(project.read(target)).toBe(generated);
});

it.each(['dist', 'locales', 'generated'])('scans a nested slice named %s but not the corresponding output directory', directory => {
    const id = 'app.nested.title';
    const configuredOutput = directory === 'generated' ? 'client/generated' : directory;
    project.write('localization.json', { languages: ['en'], default: 'en', generatedDir: 'client/generated' });
    project.write(`Features/${directory}/messages.en.json`, { [id]: 'Nested slice' });
    project.write(`${configuredOutput}/messages.en.json`, { [id]: 'Not source' });
    expect(project.cli('build').status).toBe(0);
    const result = project.node('--input-type=module', '--eval', `
        import { catalogLoaders } from './client/generated/localization-loaders.ts';
        console.log(JSON.stringify(await catalogLoaders.nested.en()));
    `);
    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual({ [id]: 'Nested slice' });
});

it.each(['build', 'check'])('rejects duplicate IDs across slices in %s', command => {
    project.write('Features/Other/messages.en.json', { [title]: 'Duplicate' });
    const result = project.cli(command);
    expect(result.status).toBe(1);
    expect(result.stderr).toContain(title);
    expect(result.stderr).toContain(project.path('Features/Hours/messages.en.json'));
    expect(result.stderr).toContain(project.path('Features/Other/messages.en.json'));
});

it('rejects duplicate IDs inside the same source file', () => {
    project.write('Features/Hours/messages.en.json', `{"${title}":"first","${title}":"second"}`);
    expect(project.cli('build').status).toBe(1);
});
