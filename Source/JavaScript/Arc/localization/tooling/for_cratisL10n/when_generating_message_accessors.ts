// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { english, givenProject, people, title } from './given.js';

const project = givenProject();
const accessors = 'generated/messages.ts';

function evaluate(script: string): unknown {
    project.linkArc();
    const result = project.node('--input-type=module', '--eval', script);
    expect(result.stderr).toBe('');
    expect(result.status).toBe(0);
    return JSON.parse(result.stdout);
}

it('formats through the shared locale store, follows a language change and falls back like t', () => {
    project.write('locales/fr/hours.json', { [title]: 'Heures' });
    expect(project.cli('build').status).toBe(0);

    expect(evaluate(`
        import { Globals } from '@cratis/arc';
        import { createLocale } from '@cratis/arc/localization';
        import { createCatalogRegistry } from '@cratis/arc/localization/catalog';
        import { catalogLoaders } from './generated/localization-loaders.ts';
        import { hours_title, m } from './${accessors}';

        const read = () => [m.hours.title(), hours_title(), m.hours.people({ count: 1, team: 'Arc' }), m.hours.people({ count: 2, team: 'Arc' })];
        const withoutLocale = read();
        const locale = createLocale({
            supported: ['en', 'fr'],
            catalogRegistry: createCatalogRegistry({ default: 'en', catalog: [catalogLoaders.hours] }),
        });
        Globals.locale = locale;
        await locale.ready;
        const inEnglish = read();
        await locale.setLanguage('fr');
        console.log(JSON.stringify({ withoutLocale, inEnglish, inFrench: read() }));
    `)).toEqual({
        withoutLocale: [title, title, people, people],
        inEnglish: ['Hours', 'Hours', 'One person', '2 people with Arc'],
        inFrench: ['Heures', 'Heures', 'One person', '2 people with Arc'],
    });
});

it('groups accessors by the ID path and maps segments that are not identifiers', () => {
    const ids = ['app.sign-in.title', 'app.sign-in.2fa.code sent', 'app.hours.list.empty', 'app.hours.__proto__', 'app.hours.delete'];
    project.write('Features/Hours/messages.en.json', Object.fromEntries(ids.map(id => [id, 'Text'])));
    expect(project.cli('build').status).toBe(0);

    expect(evaluate(`
        import * as accessors from './${accessors}';
        const { m } = accessors;
        console.log(JSON.stringify([
            m.sign_in.title(), m.sign_in._2fa.code_sent(), m.hours.list.empty(), m.hours.__proto__(), m.hours.delete(),
            Object.keys(accessors).sort(),
        ]));
    `)).toEqual([...ids, ['hours___proto__', 'hours_delete', 'hours_list_empty', 'm', 'sign_in__2fa_code_sent', 'sign_in_title']]);
});

it('maps every character outside the ASCII identifier alphabet, whatever Unicode version Node has', () => {
    // U+16EA0 became an identifier character in Unicode 16, so Node versions disagree on it; the others are long-standing letters.
    const ids = ['app.hours.blåbær', 'app.hours.tag\u{16EA0}', 'app.hours.日本.title'];
    project.write('Features/Hours/messages.en.json', Object.fromEntries(ids.map(id => [id, 'Text'])));
    expect(project.cli('build').status).toBe(0);

    expect(evaluate(`
        import * as accessors from './${accessors}';
        const { m } = accessors;
        console.log(JSON.stringify([m.hours.bl_b_r(), m.hours.tag_(), m.hours.__.title(), Object.keys(accessors).sort()]));
    `)).toEqual([...ids, ['hours____title', 'hours_bl_b_r', 'hours_tag_', 'm']]);
});

it('gives the groups no members inherited from Object', () => {
    project.write('Features/Hours/messages.en.json', { 'app.hours.title': 'Hours', 'app.hours.toString': 'Text', 'app.hours.list.empty': 'Empty' });
    expect(project.cli('build').status).toBe(0);

    expect(evaluate(`
        import { m } from './${accessors}';
        console.log(JSON.stringify([
            m.hours.toString(), typeof m.hours.valueOf, typeof m.hours.list.toString, typeof m.toString,
            [m, m.hours, m.hours.list].map(group => Object.getPrototypeOf(group)),
        ]));
    `)).toEqual(['app.hours.toString', 'undefined', 'undefined', 'undefined', [null, null, null]]);
});

it('emits the same accessors whatever the order of the source catalog', () => {
    expect(project.cli('build').status).toBe(0);
    const generated = project.read(accessors);
    project.write('Features/Hours/messages.en.json', { [people]: english[people], [title]: english[title] });
    expect(project.cli('build').status).toBe(0);
    expect(project.read(accessors)).toBe(generated);
});

it('emits an empty accessor object for an app without messages', () => {
    project.write('Features/Hours/messages.en.json', {});
    expect(project.cli('build').status).toBe(0);
    expect(evaluate(`
        import { m } from './${accessors}';
        console.log(JSON.stringify(m));
    `)).toEqual({});
});

it.each([
    { reason: 'two IDs map to the same identifier', ids: ['app.hours.sign-in', 'app.hours.sign_in'] },
    { reason: 'two non-ASCII IDs map to the same identifier', ids: ['app.hours.blå', 'app.hours.blø'] },
    { reason: 'a nested ID flattens to the name of another', ids: ['app.hours.list_empty', 'app.hours.list.empty'] },
    { reason: 'a message is also a group', ids: ['app.hours.list', 'app.hours.list.empty'] },
    { reason: 'a mapped group is also a message', ids: ['app.hours.list-all.empty', 'app.hours.list_all'] },
])('fails the build when $reason', ({ ids }) => {
    project.write('Features/Hours/messages.en.json', Object.fromEntries(ids.map(id => [id, 'Text'])));
    const result = project.cli('build');
    expect(result.status).toBe(1);
    for (const id of ids) expect(result.stderr).toContain(id);
});
