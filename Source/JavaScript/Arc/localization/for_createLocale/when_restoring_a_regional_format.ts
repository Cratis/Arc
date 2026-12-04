// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, expect, it, vi } from 'vitest';
import { createLocale } from '../index.js';

afterEach(() => vi.unstubAllGlobals());

function stubStorage(initial?: string) {
    const items = new Map<string, string>(initial === undefined ? [] : [['format', initial]]);
    vi.stubGlobal('window', { localStorage: {
        getItem: (key: string) => items.get(key) ?? null,
        setItem: (key: string, value: string) => { items.set(key, value); },
        removeItem: (key: string) => { items.delete(key); },
    } });
    return items;
}

describe('when restoring a regional format', () => {
    it('restores, saves and removes the format with a format storage key', () => {
        const items = stubStorage('en-GB');
        const locale = createLocale({ supported: ['en', 'nb'], formatStorageKey: 'format' });
        expect(locale.getSnapshot().formatLocale).toBe('en-GB');

        locale.setFormatLocale('nb-NO');
        expect(items.get('format')).toBe('nb-NO');

        locale.setFormatLocale(undefined);
        expect(items.has('format')).toBe(false);
        expect(locale.getSnapshot().formatLocale).toBe('en');
    });

    it('writes nothing without a format storage key', () => {
        const items = stubStorage();
        createLocale({ supported: ['en'] }).setFormatLocale('nb-NO');

        expect(items.size).toBe(0);
    });

    it('ignores an invalid saved format', () => {
        stubStorage('not a tag');

        expect(createLocale({ supported: ['en'], formatStorageKey: 'format' }).getSnapshot().formatLocale).toBe('en');
    });

    it('keeps the hydrated format for the server snapshot while the client uses the saved one', () => {
        stubStorage('en-GB');
        const locale = createLocale({
            supported: ['en', 'nb'], formatStorageKey: 'format', hydration: { locale: 'nb', formatLocale: 'nb-NO' },
        });

        expect(locale.getServerSnapshot().formatLocale).toBe('nb-NO');
        expect(locale.getSnapshot().formatLocale).toBe('en-GB');
    });
});

describe('when a saved regional format meets server hydration', () => {
    it.each([
        ['hydration without a format', { locale: 'nb' }, 'nb'],
        ['hydration with the locale as format', { locale: 'nb', formatLocale: 'nb' }, 'nb'],
        ['no hydration', undefined, 'en'],
    ])('keeps the server snapshot following the language for %s', (_, hydration, expected) => {
        stubStorage('en-GB');
        const locale = createLocale({ supported: ['en', 'nb'], formatStorageKey: 'format', hydration });

        expect(locale.getServerSnapshot().formatLocale).toBe(expected);
    });

    it('keeps the server snapshot following the language when a catalog loads for a differing server locale', async () => {
        stubStorage('en-GB').set('lang', 'en');
        const catalogRegistry = { load: async () => ({ t: () => 'x' }) } as never;
        const locale = createLocale({
            supported: ['en', 'nb'], storageKey: 'lang', formatStorageKey: 'format', catalogRegistry, hydration: { locale: 'nb' },
        });
        await locale.ready;

        expect(locale.getServerSnapshot()).toMatchObject({ locale: 'nb', formatLocale: 'nb' });
        expect(locale.getSnapshot().formatLocale).toBe('en-GB');
    });
});

describe('when the server and client snapshots are compared after hydration with a catalog', () => {
    const catalogRegistry = { load: async () => ({ t: () => 'x' }) } as never;

    it('shares one snapshot when language and format agree', async () => {
        const locale = createLocale({ supported: ['en', 'nb'], catalogRegistry, hydration: { locale: 'en' } });
        await locale.ready;

        expect(locale.getSnapshot()).toBe(locale.getServerSnapshot());
    });

    it('uses separate snapshots when the saved format differs', async () => {
        stubStorage('en-GB');
        const locale = createLocale({ supported: ['en', 'nb'], formatStorageKey: 'format', catalogRegistry, hydration: { locale: 'en' } });
        await locale.ready;

        expect(locale.getSnapshot()).not.toBe(locale.getServerSnapshot());
        expect(locale.getServerSnapshot().formatLocale).toBe('en');
    });
});
