// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { spawnSync } from 'node:child_process';
import { rmSync } from 'node:fs';
import { build } from 'vite';
import { it } from 'vitest';
import { localization } from '../index.js';
import { givenApp } from './given.js';

const app = givenApp();

it.each([
    { source: 'the Vite root by default', viteRoot: '.', root: undefined },
    { source: 'a relative root outside Vite', viteRoot: 'web', root: '..' },
])('bundles lazy catalogs from $source without requiring source files at runtime', async ({ viteRoot, root }) => {
    app.write('Features/Details/messages.en.json', { 'app.hours.details': 'Details', 'app.details.title': 'All details' });
    app.write('locales/fr/hours.json', { 'app.hours.title': 'Heures' });
    app.write('localization.json', { languages: ['en', 'fr'], default: 'fr', aliases: { 'fr-CA': 'fr' } });
    app.write(`${viteRoot}/main.ts`, `
        import { catalogLoaders, localizationPolicy } from '${root ?? '.'}/generated/localization-loaders';
        console.log(JSON.stringify([localizationPolicy, await catalogLoaders.hours.en(), await catalogLoaders.hours.fr()]));
    `);

    await build({
        root: app.path(viteRoot), configFile: false, logLevel: 'silent',
        plugins: [root === undefined ? localization() : localization({ root })], build: { ssr: 'main.ts' },
    });
    rmSync(app.path('Features'), { recursive: true });
    rmSync(app.path('locales'), { recursive: true });
    const result = spawnSync(process.execPath, [app.path(`${viteRoot}/dist/main.js`)], { encoding: 'utf8' });
    expect(result.stderr).toBe('');
    expect(result.status).toBe(0);
    expect(JSON.parse(result.stdout)).toEqual([
        { supported: ['en', 'fr'], defaultLocale: 'fr', aliases: { 'fr-CA': 'fr' } },
        { 'app.hours.title': 'Hours', 'app.hours.details': 'Details' },
        { 'app.hours.title': 'Heures' },
    ]);
});
