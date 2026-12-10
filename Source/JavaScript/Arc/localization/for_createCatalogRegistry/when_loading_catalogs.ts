// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { rejects } from 'node:assert/strict';
import { expect, it, vi } from 'vitest';
import { arcCatalogTemplateRevision, createCatalogRegistry, type ArcCatalogPack, type CatalogPack } from '../catalog.js';
import { checkPack } from '../catalogPack.js';
import { arcCoreVersion } from '../coreVersion.js';

const [major, minor] = arcCoreVersion.split('.').map(Number);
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

it('loads a pack for another product below app copy at the same locale and above English fallback', async () => {
    const saved = 'event-models.saved';
    const failed = 'event-models.failed';
    const productPack: CatalogPack = {
        manifest: { ...pack.manifest, product: '@cratis/event-models', coreRange: '>=1.2.0 <1.3.0' },
        messages: { [saved]: 'Enregistré', [failed]: 'Échec' },
    };
    const onDiagnostic = vi.fn();
    const registry = createCatalogRegistry({
        default: 'en',
        products: { '@cratis/event-models': '1.2.3' },
        catalog: [{ [saved]: 'Saved', [failed]: 'Failed' }, { fr: () => ({ [saved]: 'Modèle enregistré' }) }, productPack],
        onDiagnostic,
    });

    const french = await registry.load('fr');
    const english = await registry.load('en');

    expect(french.t(saved)).toBe('Modèle enregistré');
    expect(french.t(failed)).toBe('Échec');
    expect(english.t(failed)).toBe('Failed');
    expect(onDiagnostic).not.toHaveBeenCalled();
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

it.each([
    ['direct with no locale', { ...pack, manifest: { ...pack.manifest, locale: undefined } }, false],
    ['direct with a numeric locale', { ...pack, manifest: { ...pack.manifest, locale: 42 } }, false],
    ['lazy with a numeric range', { ...pack, manifest: { ...pack.manifest, coreRange: 42 } }, true],
    ['lazy with invalid coverage', { ...pack, manifest: { ...pack.manifest, coverage: 'all' } }, true],
    ['lazy with missing messages', { manifest: pack.manifest }, true],
])('diagnoses a malformed pack: %s', async (_scenario, data, lazy) => {
    const onDiagnostic = vi.fn();
    const malformed = data as unknown as ArcCatalogPack;
    const registry = createCatalogRegistry({ default: 'en', catalog: [lazy ? { fr: () => malformed } : malformed], onDiagnostic });

    expect((await registry.load('fr')).t(required)).toBe('A value is required.');
    expect(onDiagnostic).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
});

it.each([
    ['25.11.0-pr123.1', true],
    ['25.11.2-rc.1+build.sha', true],
    ['25.12.0-pr123.1', false],
])('checks prerelease core %s by major and minor', (version, accepted) => {
    const onDiagnostic = vi.fn();
    const manifest = { ...pack.manifest, coreRange: '>=25.11.0 <25.12.0' };

    expect(checkPack(manifest, version, 'fr', onDiagnostic)).toBe(accepted);
    expect(onDiagnostic).toHaveBeenCalledTimes(accepted ? 0 : 1);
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

it('warns when a pack for another product supplies arc.* keys', async () => {
    const onDiagnostic = vi.fn();
    const productPack: CatalogPack = {
        manifest: { ...pack.manifest, product: '@cratis/event-models', coreRange: '>=1.2.0 <1.3.0' },
        messages: { [required]: 'Valeur requise.', 'event-models.saved': 'Enregistré' },
    };
    const registry = createCatalogRegistry({ default: 'en', products: { '@cratis/event-models': '1.2.3' }, catalog: [productPack], onDiagnostic });
    await registry.load('fr');
    expect(onDiagnostic).toHaveBeenCalledWith(expect.objectContaining({ severity: 'warning', message: expect.stringContaining('arc.* keys') }));
});
