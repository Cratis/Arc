// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { mkdirSync, unlinkSync } from 'node:fs';
import { posix } from 'node:path';
import { createServer, normalizePath } from 'vite';
import { it } from 'vitest';
import { localization } from '../index.js';
import { givenApp } from './given.js';

const app = givenApp();

it.each([
    { source: 'the Vite root by default', external: false },
    { source: 'an absolute root outside Vite', external: true },
])('reloads the lazy map after policy and catalog edits under $source', async ({ external }) => {
    const root = app.path(external ? 'web' : '.');
    mkdirSync(root, { recursive: true });
    const server = await createServer({
        root, configFile: false, logLevel: 'silent', server: { middlewareMode: true },
        plugins: [external ? localization({ root: app.path('.') }) : localization()],
    });
    const url = external
        ? posix.join('/@fs', normalizePath(app.path('generated/localization-loaders.ts')))
        : '/generated/localization-loaders.ts';
    const languages = { languages: ['en', 'fr'], default: 'en' };
    const french = 'locales/fr/hours.json';
    try {
        await vi.waitFor(() => expect(server.watcher.getWatched()[app.path('.')]).toContain('localization.json'));
        expect((await server.ssrLoadModule(url)).catalogLoaders.hours.fr).toBeUndefined();
        app.write(french, { 'app.hours.title': 'Heures' });
        app.write('localization.json', languages);
        await vi.waitFor(async () => {
            const { catalogLoaders } = await server.ssrLoadModule(url);
            expect(await catalogLoaders.hours.fr()).toEqual({ 'app.hours.title': 'Heures' });
        });
        app.write(french, { 'app.hours.title': 'Horaires' });
        await vi.waitFor(async () => {
            const { catalogLoaders } = await server.ssrLoadModule(url);
            expect(await catalogLoaders.hours.fr()).toEqual({ 'app.hours.title': 'Horaires' });
        });
        unlinkSync(app.path(french));
        await vi.waitFor(async () => expect((await server.ssrLoadModule(url)).catalogLoaders.hours.fr).toBeUndefined());
        app.write('Features/Hours/messages.en.json', { 'app.schedule.title': 'Schedule' });
        await vi.waitFor(async () => {
            const { catalogLoaders } = await server.ssrLoadModule(url);
            expect(catalogLoaders.hours).toBeUndefined();
            expect(await catalogLoaders.schedule.en()).toEqual({ 'app.schedule.title': 'Schedule' });
        });
    } finally {
        await server.close();
    }
});
