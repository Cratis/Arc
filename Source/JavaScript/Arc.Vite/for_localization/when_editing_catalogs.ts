// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { unlinkSync } from 'node:fs';
import { createServer } from 'vite';
import { localization } from '../index.js';
import { givenApp } from './given.js';

const app = givenApp();

it('reloads the lazy map after policy changes and catalogs are created or removed', async () => {
    const server = await createServer({
        root: app.path('.'), configFile: false, logLevel: 'silent', plugins: [localization()], server: { middlewareMode: true },
    });
    const url = '/generated/localization-loaders.ts';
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
