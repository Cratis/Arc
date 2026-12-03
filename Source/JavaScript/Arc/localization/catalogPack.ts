// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { canonicalLocale } from './localeBase.js';

/** A partial dictionary of full message IDs to plain ICU MessageFormat 1 templates. */
export type MessageCatalog = Readonly<Record<string, string>>;

/** Revision of Arc's English source templates, not a compatibility boundary. */
export const arcCatalogTemplateRevision = '1';

/** Manifest for an independently distributed Arc catalog. */
export interface ArcCatalogPackManifest {
    readonly product: '@cratis/arc';
    readonly locale: string;
    readonly catalogFormat: 'icu-mf1';
    /** Of the form `>=x.y.0 <x.(y+1).0`. */
    readonly coreRange: string;
    readonly sourceTemplateRevision: string;
    readonly coverage: 'complete' | 'partial';
}

/** Data exported by an Arc language pack. */
export interface ArcCatalogPack {
    readonly manifest: ArcCatalogPackManifest;
    readonly messages: MessageCatalog;
}

/** Describes a refused pack or a compatible pack based on a different template revision. */
export interface CatalogDiagnostic {
    readonly severity: 'error' | 'warning';
    readonly message: string;
}

export function isCatalogPack(value: unknown): value is ArcCatalogPack {
    return typeof value === 'object' && value !== null
        && 'manifest' in value && typeof value.manifest === 'object' && value.manifest !== null
        && 'messages' in value && typeof value.messages === 'object' && value.messages !== null;
}

export function checkPack(
    manifest: ArcCatalogPackManifest,
    coreVersion: string | undefined,
    locale: string,
    report: (diagnostic: CatalogDiagnostic) => void,
): boolean {
    if (!hasValidManifest(manifest, locale)) {
        report({ severity: 'error', message: `Arc refused an invalid catalog pack manifest for ${locale}.` });
        return false;
    }
    if (!matchesCoreRange(manifest.coreRange, coreVersion)) {
        report({ severity: 'error', message: `Arc refused the ${locale} catalog pack: core ${coreVersion ?? '(unknown)'} is outside its same-minor range ${manifest.coreRange}.` });
        return false;
    }
    if (manifest.sourceTemplateRevision !== arcCatalogTemplateRevision) {
        report({ severity: 'warning', message: `The ${locale} Arc catalog pack uses a different English template revision.` });
    }
    return true;
}

const coverageKinds = new Set(['complete', 'partial']);

function hasValidManifest(manifest: ArcCatalogPackManifest, locale: string): boolean {
    if (manifest.product !== '@cratis/arc' || manifest.catalogFormat !== 'icu-mf1') return false;
    if (manifest.locale !== locale || canonicalLocale(manifest.locale) !== locale) return false;
    return coverageKinds.has(manifest.coverage) && typeof manifest.sourceTemplateRevision === 'string' && manifest.sourceTemplateRevision.length > 0;
}

const versionPart = '(0|[1-9][0-9]*)';
const sameMinorRange = new RegExp(`^>=${versionPart}\\.${versionPart}\\.0 <${versionPart}\\.${versionPart}\\.0$`);
const stableVersion = new RegExp(`^${versionPart}\\.${versionPart}\\.${versionPart}(?:\\+[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*)?$`);

function matchesCoreRange(range: string, coreVersion: string | undefined): boolean {
    const bounds = sameMinorRange.exec(range);
    const core = coreVersion && stableVersion.exec(coreVersion);
    if (!bounds || !core) return false;
    const [, major, minor, nextMajor, nextMinor] = bounds;
    const minorNumber = Number(minor);
    return Number.isSafeInteger(minorNumber + 1) && major === nextMajor && String(minorNumber + 1) === nextMinor
        && major === core[1] && minor === core[2];
}
