// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { expect, it } from 'vitest';
import type { ValidationMessageArguments } from '../../validation/ValidationResult.js';
import { arcCatalogTemplateRevision, createCatalogRegistry, type CatalogDiagnostic, type CatalogRegistration, type MessageCatalog } from '../catalog.js';
import { checkPack, isCatalogPack } from '../catalogPack.js';
import { arcCoreVersion } from '../coreVersion.js';
import { sharedCases } from '../for_sharedVectors/sharedVectors.js';

interface CatalogCase {
    readonly category: 'catalog';
    readonly id: string;
    readonly default: string;
    readonly catalogs: readonly { readonly locale: string; readonly source: 'app' | 'pack'; readonly messages: MessageCatalog }[];
    readonly tag: string;
    readonly messageId: string;
    readonly args?: ValidationMessageArguments;
    readonly expect: { readonly text?: string; readonly locale: string } | null;
}

interface MessageCase {
    readonly category: 'message';
    readonly id: string;
    readonly locale: string;
    readonly message: string;
    readonly args?: ValidationMessageArguments;
    readonly expect: string | null;
}

interface PackManifestCase {
    readonly category: 'pack-manifest';
    readonly id: string;
    readonly core: { readonly version: string; readonly templateRevision: string };
    readonly locale: string;
    readonly pack: { readonly manifest?: unknown; readonly messages?: unknown };
    readonly expect: { readonly accepted: boolean; readonly diagnostic: CatalogDiagnostic['severity'] | null };
}

const probe = 'arc.conformance.probe';
const messageId = 'app.conformance.message';

const [major, minor] = arcCoreVersion.split('.').map(Number);

function compatiblePack(locale: string, messages: MessageCatalog) {
    return {
        manifest: {
            product: '@cratis/arc', locale, catalogFormat: 'icu-mf1', coreRange: `>=${major}.${minor}.0 <${major}.${minor + 1}.0`,
            sourceTemplateRevision: arcCatalogTemplateRevision, coverage: 'partial',
        },
        messages,
    };
}

function noDiagnostics(diagnostic: CatalogDiagnostic): never {
    throw new Error(`Unexpected diagnostic: ${diagnostic.message}`);
}

it.each(sharedCases<CatalogCase>('catalog'))('should resolve the expected catalog for $id', async spec => {
    const catalog = spec.catalogs.map(({ locale, source, messages }) =>
        ({ [locale]: () => source === 'pack' ? compatiblePack(locale, messages) : messages }) as CatalogRegistration);
    const registry = createCatalogRegistry({ default: spec.default, catalog, onDiagnostic: noDiagnostics });

    const result = (await registry.load(spec.tag)).tWithLocale?.(spec.messageId, spec.args) ?? null;

    // A case without text resolves to the stack's own built-in English, whose wording is not part of the case.
    expect(spec.expect && 'text' in spec.expect ? result : result && { locale: result.locale }).toEqual(spec.expect);
});

it.each(sharedCases<MessageCase>('message'))('should format the expected text for $id', async spec => {
    const registry = createCatalogRegistry({
        default: spec.locale,
        catalog: [{ [spec.locale]: () => ({ [messageId]: spec.message }) }],
        onDiagnostic: noDiagnostics,
    });

    const text = (await registry.load(spec.locale)).t(messageId, spec.args) ?? null;

    expect(text).toBe(spec.expect);
});

it.each(sharedCases<PackManifestCase>('pack-manifest'))('should accept or refuse the pack for $id', async spec => {
    const diagnostics: CatalogDiagnostic['severity'][] = [];
    const onDiagnostic = (diagnostic: CatalogDiagnostic) => diagnostics.push(diagnostic.severity);
    const pack = withOwnTemplateRevision(spec);

    // The registry reads the core version from its own package, so a well-formed pack meets the case's version directly.
    const accepted = isCatalogPack(pack)
        ? checkPack(pack.manifest, spec.core.version, spec.locale, onDiagnostic)
        : await registryAccepts(pack, spec.locale, onDiagnostic);

    expect({ accepted, diagnostics }).toEqual({ accepted: spec.expect.accepted, diagnostics: spec.expect.diagnostic ? [spec.expect.diagnostic] : [] });
});

async function registryAccepts(pack: unknown, locale: string, onDiagnostic: (diagnostic: CatalogDiagnostic) => void): Promise<boolean> {
    const registry = createCatalogRegistry({ default: 'en', catalog: [{ [locale]: () => pack as MessageCatalog }], onDiagnostic });
    return (await registry.load(locale)).t(probe) === 'ok';
}

/** The template revision is compiled into the package, so a case's current revision stands for it. */
function withOwnTemplateRevision({ core: { templateRevision }, pack }: PackManifestCase): unknown {
    const manifest = pack.manifest as Record<string, unknown> | undefined;
    if (manifest?.sourceTemplateRevision !== templateRevision) return pack;
    return { ...pack, manifest: { ...manifest, sourceTemplateRevision: arcCatalogTemplateRevision } };
}
