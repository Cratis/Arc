// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { existsSync } from 'node:fs';
import { it } from 'vitest';
import { english, givenProject, title } from './given.js';

const project = givenProject();

it('exports English by feature with a content revision independent of the source file layout', () => {
    project.write('Shell/messages.en.json', { 'app.common.home': 'Home' });
    expect(project.cli('--root', project.path('.'), 'export').status).toBe(0);
    const revision = 'locales/en/.revision.json';
    const original = JSON.parse(project.read(revision)).sourceTemplateRevision;
    expect(original).toMatch(/^[0-9a-f]{64}$/);
    expect(JSON.parse(project.read('locales/en/hours.json'))).toEqual(english);
    expect(JSON.parse(project.read('locales/en/common.json'))).toEqual({ 'app.common.home': 'Home' });
    project.write('Features/Hours/messages.en.json', {});
    project.write('Features/NewHours/messages.en.json', english);
    expect(project.cli('export').status).toBe(0);
    expect(JSON.parse(project.read(revision)).sourceTemplateRevision).toBe(original);
    project.write('Features/NewHours/messages.en.json', { ...english, [title]: 'New title' });
    expect(project.cli('export').status).toBe(0);
    expect(JSON.parse(project.read(revision)).sourceTemplateRevision).not.toBe(original);
});

it('does not export invalid ICU messages', () => {
    project.write('Features/Hours/messages.en.json', { [title]: '{who' });
    expect(project.cli('export').status).toBe(1);
});

it('removes its outdated English templates without touching translations', () => {
    project.write('locales/fr/hours.json', { [title]: 'Heures' });
    expect(project.cli('export').status).toBe(0);
    project.write('Features/Hours/messages.en.json', { 'app.schedule.title': 'Schedule' });
    expect(project.cli('export').status).toBe(0);
    expect(existsSync(project.path('locales/en/hours.json'))).toBe(false);
    expect(JSON.parse(project.read('locales/en/schedule.json'))).toEqual({ 'app.schedule.title': 'Schedule' });
    expect(JSON.parse(project.read('locales/fr/hours.json'))).toEqual({ [title]: 'Heures' });
});
