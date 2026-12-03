// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';

import { existsSync } from 'node:fs';
import { english, givenProject, title } from './given.js';

const project = givenProject();

it('canonicalizes the tag, keeps existing translations and seeds only missing keys', () => {
    const file = 'locales/pt-BR/hours.json';
    project.write(file, { [title]: 'Horas' });
    expect(project.cli('add', 'pt-br').status).toBe(0);
    const config = project.read('localization.json');
    const translation = project.read(file);
    expect(JSON.parse(config)).toEqual({ languages: ['en', 'fr', 'pt-BR'], default: 'en' });
    expect(JSON.parse(translation)).toEqual({ ...english, [title]: 'Horas' });
    expect(project.cli('add', 'pt-BR').status).toBe(0);
    expect(project.read('localization.json')).toBe(config);
    expect(project.read(file)).toBe(translation);
});

it.each(['not_a_tag', '../fr'])('rejects the invalid language tag %s without modifying the policy', tag => {
    const config = project.read('localization.json');
    expect(project.cli('add', tag).status).toBe(1);
    expect(project.read('localization.json')).toBe(config);
    expect(existsSync(project.path('locales'))).toBe(false);
});

it('does not write exchange templates when adding English', () => {
    expect(project.cli('add', 'EN').status).toBe(0);
    expect(existsSync(project.path('locales/en'))).toBe(false);
});
