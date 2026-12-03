// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { rejects } from 'node:assert/strict';
import packageInfo from '@cratis/arc/package.json' with { type: 'json' };
import { expect, it, vi } from 'vitest';
import { arcCatalogTemplateRevision, createCatalogRegistry, type ArcCatalogPack } from '../catalog.js';

const [major, minor] = packageInfo.version.split('.').map(Number);
const compatibleRange = `>=${major}.${minor}.0 <${major}.${minor + 1}.0`;

const required = 'arc.validation.required';
const generic = 'arc.validation.frameworkFailure';
const pack: ArcCatalogPack = {
    manifest: {
        product: '@cratis/arc', locale: 'fr', catalogFormat: 'icu-mf1', coreRange: compatibleRange,
        sourceTemplateRevision: arcCatalogTemplateRevision, coverage: 'partial',
    },
    messages: { [required]: 'Un champ est requis.', [generic]: 'La demande a échoué.' },
};

it('resolves each key through the selected locale, its parents, the app default and built-in English', async () => {
    const loadFrench = vi.fn(async () => ({ default: { [required]: 'Une valeur est requise.' } }));
    const registry = createCatalogRegistry({
        default: 'es-MX',
        catalog: [
            { 'app.submit': 'Submit' },
            { fr: loadFrench },
            pack,
            { 'fr-CA': () => ({ 'app.submit': 'Envoyer' }), es: () => ({ 'app.cancel': 'Cancelar' }) },
        ],
    });
    const english = await registry.load('en');
    expect(english.t('app.submit')).toBe('Submit');
    expect(loadFrench).not.toHaveBeenCalled();

    const french = await registry.load('fr-ca-u-ca-gregory');
    expect(french.t('app.submit')).toBe('Envoyer');
    expect(french.t(required)).toBe('Une valeur est requise.');
    expect(french.t(generic)).toBe('La demande a échoué.');
    expect(french.t('app.cancel')).toBe('Cancelar');
    expect(french.t('arc.validation.requiredField', { field: 'Email' })).toBe('Email is required.');
    expect(english.t('app.submit')).toBe('Submit');
    expect(loadFrench).toHaveBeenCalledTimes(1);
});

it.each([
    `>=${major}.${minor + 1}.0 <${major}.${minor + 2}.0`,
    `>=${major + 1}.${minor}.0 <${major + 1}.${minor + 1}.0`,
    `>=${major}.${minor}.0 <${major}.${minor + 2}.0`,
])(
    'refuses a pack with invalid or incompatible range %s', async coreRange => {
        const onDiagnostic = vi.fn();
        const registry = createCatalogRegistry({
            default: 'en', catalog: [{ ...pack, manifest: { ...pack.manifest, coreRange } }], onDiagnostic,
        });

        expect((await registry.load('fr')).t(required)).toBe('A value is required.');
        expect(onDiagnostic).toHaveBeenCalledWith({ severity: 'error', message: expect.stringContaining(coreRange) });
    },
);

it('warns but accepts a same-minor pack made from a different template revision', async () => {
    const onDiagnostic = vi.fn();
    const registry = createCatalogRegistry({
        default: 'en', onDiagnostic,
        catalog: [{ fr: async () => ({ default: { ...pack, manifest: { ...pack.manifest, sourceTemplateRevision: 'previous' } } }) }],
    });

    expect((await registry.load('fr')).t(required)).toBe('Un champ est requis.');
    expect(onDiagnostic).toHaveBeenCalledWith(expect.objectContaining({ severity: 'warning' }));
});

it('can retry loading a catalog without invalidating an earlier snapshot', async () => {
    let calls = 0;
    const fr = async () => {
        if (calls++ === 0) throw new Error('load failed');
        return { [required]: 'Un champ est requis.' };
    };
    const registry = createCatalogRegistry({ default: 'en', catalog: [{ fr }] });
    const english = await registry.load('en');

    await rejects(registry.load('fr'));
    expect((await registry.load('fr')).t(required)).toBe('Un champ est requis.');
    expect(english.t(required)).toBe('A value is required.');
});
