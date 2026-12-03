// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createCatalogRegistry, type MessageCatalog } from '../catalog.js';
import { createLocale } from '../index.js';
import { describe, expect, it, vi } from 'vitest';

function localeWithSlowCatalog() {
    let finishSlowCatalog!: (catalog: MessageCatalog) => void;
    const slowCatalog = new Promise<MessageCatalog>(resolve => { finishSlowCatalog = resolve; });
    const onChange = vi.fn();
    const locale = createLocale({
        supported: ['en', 'nb', 'fr'], defaultLocale: 'en', onChange,
        catalogRegistry: createCatalogRegistry({ default: 'en', catalog: [{
            en: () => ({ greeting: 'Hello, {name}' }),
            nb: () => slowCatalog,
            fr: () => ({ greeting: 'Bonjour, {name}' }),
        }] }),
    });
    return { locale, onChange, finishSlowCatalog };
}

describe('when changing a language with catalogs', () => {
    it('keeps the current text while loading and only publishes the latest request', async () => {
        const { locale, onChange, finishSlowCatalog } = localeWithSlowCatalog();
        expect(await locale.ready).toBe(true);
        const initial = locale.getSnapshot();
        const values = { name: 'Ada' };
        const published: string[] = [];
        locale.subscribe(() => published.push(`${locale.getSnapshot().locale}: ${locale.t('greeting', values)}`));

        const earlier = locale.setLanguage('nb-NO');
        expect(locale.getSnapshot()).toBe(initial);
        expect(locale.t('greeting', values)).toBe('Hello, Ada');
        expect(await locale.setLanguage('fr-FR')).toBe(true);
        finishSlowCatalog({ greeting: 'Hei, {name}' });

        expect(await earlier).toBe(false);
        expect(published).toEqual(['fr: Bonjour, Ada']);
        expect(onChange.mock.calls).toEqual([['fr']]);
        expect(Object.isFrozen(locale.getSnapshot())).toBe(true);
        expect(initial.t?.('greeting', values)).toBe('Hello, Ada');
    });

    it('does not cancel a supported selection in flight when the next tag is unsupported', async () => {
        const { locale, onChange, finishSlowCatalog } = localeWithSlowCatalog();
        await locale.ready;

        const change = locale.setLanguage('nb');
        expect(await locale.setLanguage('xx')).toBe(false);
        finishSlowCatalog({ greeting: 'Hei, {name}' });

        expect(await change).toBe(true);
        expect(locale.getSnapshot().locale).toBe('nb');
        expect(locale.t('greeting', { name: 'Ada' })).toBe('Hei, Ada');
        expect(onChange).toHaveBeenCalledExactlyOnceWith('nb');
    });

    it('reports a failing persistence callback without rejecting a committed change', async () => {
        const reportError = vi.spyOn(console, 'error').mockImplementation(() => {});
        try {
            const locale = createLocale({
                supported: ['en', 'nb'],
                onChange: () => { throw new Error('Offline'); },
            });

            expect(await locale.setLanguage('nb')).toBe(true);
            expect(locale.getSnapshot().locale).toBe('nb');
            expect(reportError).toHaveBeenCalledTimes(1);
        } finally {
            reportError.mockRestore();
        }
    });

    it.each(['nb', 'de'])('preserves the committed language and text when %s cannot be selected', async tag => {
        const onChange = vi.fn();
        const locale = createLocale({
            supported: ['en', 'nb'], onChange,
            catalogRegistry: createCatalogRegistry({ default: 'en', catalog: [{
                en: () => ({ greeting: 'Hello' }),
                nb: () => Promise.reject(new Error('Offline')),
            }] }),
        });
        await locale.ready;
        const before = locale.getSnapshot();
        const listener = vi.fn();
        locale.subscribe(listener);

        expect(await locale.setLanguage(tag)).toBe(false);
        expect(locale.getSnapshot()).toBe(before);
        expect(locale.t('greeting')).toBe('Hello');
        expect(listener).not.toHaveBeenCalled();
        expect(onChange).not.toHaveBeenCalled();
    });
});
