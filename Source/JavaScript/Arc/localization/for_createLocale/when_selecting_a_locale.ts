// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, expect, it, vi } from 'vitest';
import { createLocale, defineTranslations } from '../index.js';

const catalogue = defineTranslations('en', { title: 'Name' }, { nb: { title: 'Navn' } });

afterEach(() => vi.unstubAllGlobals());

it('updates independent subscribed snapshots only for supported changes', () => {
    const locale = createLocale({ catalogue, formatLocale: 'en-GB' });
    const other = createLocale({ catalogue });
    const changes = vi.fn();
    const unsubscribe = locale.subscribe(changes);
    const initial = locale.getSnapshot();

    locale.setLocale('es');
    locale.setLocale('invalid_tag');
    locale.setLocale('EN');
    expect(locale.getSnapshot()).toBe(initial);
    locale.setLocale('NB');
    expect(locale.getSnapshot()).toEqual({ locale: 'nb', supported: ['en', 'nb'], formatLocale: 'en-GB' });
    expect(locale.getServerSnapshot()).toBe(initial);
    expect(other.getSnapshot().locale).toBe('en');
    expect(changes).toHaveBeenCalledOnce();
    unsubscribe();
    locale.setLocale('en');
    expect(changes).toHaveBeenCalledOnce();
});

it.each([
    { saved: 'NB', detect: true, expected: 'nb' },
    { saved: 'fr', detect: true, expected: 'nb' },
    { saved: 'fr', detect: false, expected: 'en' },
])('uses a valid saved selection, then opt-in browser detection, then default ($saved/$detect)', ({ saved, detect, expected }) => {
    const storage = { getItem: vi.fn(() => saved), setItem: vi.fn() };
    vi.stubGlobal('window', { localStorage: storage, navigator: { languages: ['da', 'nb-NO'] } });
    const locale = createLocale({ catalogue, storageKey: 'language', detectBrowserLanguage: detect });

    expect(locale.getSnapshot().locale).toBe(expected);
    expect(locale.getServerSnapshot().locale).toBe('en');
    expect(storage.getItem).toHaveBeenCalledWith('language');
    expect(storage.setItem).not.toHaveBeenCalled();
    locale.setLocale(expected === 'nb' ? 'en' : 'nb');
    expect(storage.setItem).toHaveBeenCalledWith('language', expected === 'nb' ? 'en' : 'nb');
});

it('does not touch browser storage without a key, and stays usable when storage is blocked', () => {
    const storage = vi.fn(() => { throw new Error('Access denied'); });
    vi.stubGlobal('window', Object.defineProperty({}, 'localStorage', { get: storage }));
    createLocale({ catalogue });
    expect(storage).not.toHaveBeenCalled();
    const locale = createLocale({ catalogue, storageKey: 'language' });
    locale.setLocale('nb');
    expect(locale.getSnapshot().locale).toBe('nb');
});

it('syncs changes from the same storage location without writing them back', () => {
    const browser = new EventTarget();
    const storage = { getItem: vi.fn(), setItem: vi.fn() };
    vi.stubGlobal('window', Object.assign(browser, { localStorage: storage }));
    const locale = createLocale({ catalogue, storageKey: 'language' });
    const changes = vi.fn();
    const unsubscribe = locale.subscribe(changes);
    const storageChange = (key: string, newValue: string) => browser.dispatchEvent(
        Object.assign(new Event('storage'), { storageArea: storage, key, newValue })
    );
    storageChange('another-key', 'nb');
    storageChange('language', 'nb');
    expect(locale.getSnapshot().locale).toBe('nb');
    expect(changes).toHaveBeenCalledOnce();
    expect(storage.setItem).not.toHaveBeenCalled();
    unsubscribe();
    storageChange('language', 'en');
    expect(changes).toHaveBeenCalledOnce();
});
