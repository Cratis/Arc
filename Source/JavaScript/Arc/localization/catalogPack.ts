// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { canonicalLocale } from './localeBase.js';

/** A partial dictionary of full message IDs to plain ICU MessageFormat 1 templates. */
export type MessageCatalog = Readonly<Record<string, string>>;

/** Revision of Arc's English source templates, not a compatibility boundary. */
export const arcCatalogTemplateRevision = '1';

/** Manifest for an independently distributed catalog. */
export interface CatalogPackManifest {
    readonly product: string;
    readonly locale: string;
    readonly catalogFormat: 'icu-mf1';
    /** Of the form `>=x.y.0 <x.(y+1).0`. */
    readonly coreRange: string;
    readonly sourceTemplateRevision: string;
    readonly coverage: 'complete' | 'partial';
}

/** Manifest for an independently distributed Arc catalog. */
export interface ArcCatalogPackManifest extends CatalogPackManifest {
    readonly product: '@cratis/arc';
}

/** Data exported by a language pack. */
export interface CatalogPack {
    readonly manifest: CatalogPackManifest;
    readonly messages: MessageCatalog;
}

/** Data exported by an Arc language pack. */
export interface ArcCatalogPack extends CatalogPack {
    readonly manifest: ArcCatalogPackManifest;
}

/** The core a pack is checked against. */
export interface CatalogCore {
    readonly version: string;
    readonly templateRevision: string;
}

interface CatalogPackHost extends CatalogCore {
    readonly products?: Readonly<Record<string, string>>;
}

/** Describes a refused pack or a compatibility warning. */
export interface CatalogDiagnostic {
    readonly severity: 'error' | 'warning';
    readonly message: string;
}

export function isCatalogPackCandidate(value: unknown): boolean {
    return isRecord(value) && (hasPackField(value, 'manifest') || hasPackField(value, 'messages'));
}

export function isCatalogPack(value: unknown): value is CatalogPack {
    return isRecord(value) && isManifest(value.manifest) && isRecord(value.messages)
        && Object.values(value.messages).every(message => typeof message === 'string');
}

function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function hasPackField(value: Record<string, unknown>, field: string): boolean {
    // A string here can be an app message, and a function can be a tag loader.
    return Object.hasOwn(value, field) && typeof value[field] !== 'string' && typeof value[field] !== 'function';
}

const manifestStringFields = ['product', 'locale', 'coreRange', 'sourceTemplateRevision'];
const coverageKinds = new Set<unknown>(['complete', 'partial']);

function isManifest(value: unknown): value is CatalogPackManifest {
    if (!isRecord(value) || value.catalogFormat !== 'icu-mf1') return false;
    return coverageKinds.has(value.coverage) && manifestStringFields.every(field => isNonEmptyString(value[field]));
}

function isNonEmptyString(value: unknown): value is string {
    return typeof value === 'string' && value.length > 0;
}

export function checkPack(
    manifest: ArcCatalogPackManifest,
    coreVersion: string,
    locale: string,
    report: (diagnostic: CatalogDiagnostic) => void,
): boolean {
    return checkPackForCore(manifest, { version: coreVersion, templateRevision: arcCatalogTemplateRevision }, locale, report);
}

export function checkPackForCore(
    manifest: CatalogPackManifest,
    { version, templateRevision, products }: CatalogPackHost,
    locale: string,
    report: (diagnostic: CatalogDiagnostic) => void,
): boolean {
    if (manifest.locale !== locale || canonicalLocale(locale) !== locale) {
        report({ severity: 'error', message: `Arc refused an invalid catalog pack manifest for ${locale}.` });
        return false;
    }
    if (manifest.product !== '@cratis/arc') return checkProductPack(manifest, products, report);

    const range = rangeLine(manifest.coreRange);
    if (range === undefined || range !== versionLine(version)) {
        report({ severity: 'error', message: `Arc refused the ${locale} catalog pack: core ${version} is outside its same-minor range ${manifest.coreRange}.` });
        return false;
    }
    if (manifest.sourceTemplateRevision !== templateRevision) {
        report({ severity: 'warning', message: `The ${locale} Arc catalog pack uses a different English template revision.` });
    }
    return true;
}

const versionPart = '(0|[1-9][0-9]*)';
const versionIdentifiers = '[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*';
const sameMinorRange = new RegExp(`^>=${versionPart}\\.${versionPart}\\.0 <${versionPart}\\.${versionPart}\\.0$`);
const packageVersion = new RegExp(`^${versionPart}\\.${versionPart}\\.${versionPart}(?:-${versionIdentifiers})?(?:\\+${versionIdentifiers})?$`);

function rangeLine(range: string): string | undefined {
    const bounds = sameMinorRange.exec(range);
    if (!bounds) return undefined;
    const [, major, minor, nextMajor, nextMinor] = bounds;
    if (major !== nextMajor) return undefined;
    const nextMinorNumber = Number(minor) + 1;
    if (!Number.isSafeInteger(nextMinorNumber) || String(nextMinorNumber) !== nextMinor) return undefined;
    return `${major}.${minor}`;
}

function versionLine(version: string): string | undefined {
    const release = packageVersion.exec(version);
    return release ? `${release[1]}.${release[2]}` : undefined;
}

function checkProductPack(
    { product, locale, coreRange }: CatalogPackManifest,
    products: Readonly<Record<string, string>> | undefined,
    report: (diagnostic: CatalogDiagnostic) => void,
): boolean {
    const range = rangeLine(coreRange);
    if (range === undefined) {
        report({ severity: 'error', message: `Arc refused the ${locale} catalog pack: ${coreRange} is not a valid same-minor range.` });
        return false;
    }
    const version = products && Object.hasOwn(products, product) ? products[product] : undefined;
    const line = version === undefined ? undefined : versionLine(version);
    if (line === undefined) {
        report({ severity: 'warning', message: `Arc could not verify ${product} compatibility for the ${locale} catalog pack: no valid product version was supplied.` });
    } else if (line !== range) {
        report({ severity: 'error', message: `Arc refused the ${locale} catalog pack: ${product} ${version} is outside its same-minor range ${coreRange}.` });
        return false;
    }
    return true;
}
