// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { rmSync } from 'node:fs';
import { build } from 'vite';
import { localization } from '../index.js';
import { givenApp } from './given.js';

const app = givenApp();

it('bundles one lazy feature entry across multiple English slices without requiring source files at runtime', async () => {
    app.write('Features/Details/messages.en.json', { 'app.hours.details': 'Details', 'app.details.title': 'All details' });
    app.write('locales/fr/hours.json', { 'app.hours.title': 'Heures' });
    app.write('localization.json', { languages: ['en', 'fr'], default: 'en' });
    app.write('main.ts', `
        import { catalogLoaders } from './generated/localization-loaders';
        console.log(JSON.stringify([await catalogLoaders.hours.en(), await catalogLoaders.hours.fr()]));
    `);

    await build({ root: app.path('.'), configFile: false, logLevel: 'silent', plugins: [localization()], build: { ssr: 'main.ts' } });
    rmSync(app.path('Features'), { recursive: true });
    rmSync(app.path('locales'), { recursive: true });
    const result = spawnSync(process.execPath, [app.path('dist/main.js')], { encoding: 'utf8' });
    expect(result.stderr).toBe('');
    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual([
        { 'app.hours.title': 'Hours', 'app.hours.details': 'Details' },
        { 'app.hours.title': 'Heures' },
    ]);
});
