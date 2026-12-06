// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { join } from 'node:path';
import { canonicalLocale } from '../localeBase.js';
import { messageArguments, scalarArgumentType, type MessageArguments } from './messageArguments.js';
import { findPacks, platformTemplates, readPack, type InstalledPack, type Product, type Report } from './packs.js';
import { collectValidation, entries, fileExists, isRecord, readDictionary, readEnglish, readJson, ValidationError, type Dictionary, type EnglishCatalogs, type LocalizationProject } from './project.js';
import { isBokmal, needsNorwegianAlias, sourceTemplateRevision } from './templates.js';

interface Diagnostics {
    readonly error: Report;
    readonly warn: Report;
}

type Signatures = ReadonlyMap<string, MessageArguments | undefined>;
interface CatalogSource {
    readonly signatures: Signatures;
    readonly complete: boolean;
}
interface PlatformSource extends CatalogSource {
    readonly revision?: string;
}

type TemplateLookup = (product: Product) => PlatformSource | undefined;

function readSignatures(messages: Dictionary, label: (id: string) => string, error: Report): Signatures {
    return new Map(Object.entries(messages).map(([id, message]) => [id, collectValidation(() => messageArguments(message, label(id)), error)]));
}

function compareMessages(translated: Dictionary, source: CatalogSource | undefined, label: string, error: Report): void {
    for (const id of Object.keys(translated).sort()) compareMessage([id, translated[id]], source, label, error);
}

function compareMessage([id, translated]: [string, string], source: CatalogSource | undefined, label: string, error: Report): void {
    const actual = collectValidation(() => messageArguments(translated, `${label}: ${id}`), error);
    if (!source) return;
    if (source.complete && !source.signatures.has(id)) error(`${label}: unknown message ID ${id}.`);
    const expected = source.signatures.get(id);
    if (!actual || !expected) return;
    if (!compatibleArguments(actual, expected)) {
        error(`${label}: ${id} changed placeholder names or types compared with English.`);
    }
}

export function compatibleArguments(actual: MessageArguments, expected: MessageArguments): boolean {
    if (actual.size !== expected.size) return false;
    // Plain placeholders can render any scalar, including the number used by an English plural.
    return [...expected].every(([name, type]) => {
        const translatedType = actual.get(name);
        return translatedType === type || translatedType === scalarArgumentType;
    });
}

function reportMissing(translated: Dictionary, english: Signatures, label: string, report: Report): void {
    const missing = [...english.keys()].sort().filter(id => !Object.hasOwn(translated, id));
    if (missing.length > 0) report(`${label}: missing entries: ${missing.join(', ')}.`);
}

function checkRevision(project: LocalizationProject, english: EnglishCatalogs, diagnostics: Diagnostics): void {
    const file = join(project.root, 'locales', 'en', '.revision.json');
    if (!fileExists(file)) return;
    const metadata = collectValidation(() => readJson(file), diagnostics.error);
    if (metadata === undefined) return;
    if (!isRecord(metadata) || typeof metadata.sourceTemplateRevision !== 'string') {
        diagnostics.error(`${file}: expected a sourceTemplateRevision string.`);
    } else if (metadata.sourceTemplateRevision !== sourceTemplateRevision(english)) {
        diagnostics.warn(`${file}: English template revision mismatch. Run cratis-l10n export to refresh the templates.`);
    }
}

function checkOverrides(overrides: Dictionary, file: string, templates: TemplateLookup, error: Report): void {
    for (const [id, message] of Object.entries(overrides)) {
        const product = /^((?:arc|components))\..+$/u.exec(id)?.[1] as Product | undefined;
        if (!product) error(`${file}: override ${id} must target an arc.* or components.* ID.`);
        compareMessage([id, message], product ? templates(product) : undefined, file, error);
    }
}

function checkAppTranslations(project: LocalizationProject, sources: AppSources, templates: TemplateLookup, diagnostics: Diagnostics): void {
    const locales = join(project.root, 'locales');
    const configured = new Set(project.languages.filter(tag => tag !== 'en'));
    const authored = entries(locales).filter(entry => entry.isDirectory() && entry.name !== 'en' && !entry.name.startsWith('.'));
    for (const { name } of authored) {
        if (canonicalLocale(name) !== name) diagnostics.error(`${join(locales, name)}: expected a canonical language tag.`);
        configured.add(name);
    }
    for (const tag of [...configured].sort()) checkLocale(join(locales, tag), sources, templates, diagnostics);
}

interface AppSources {
    readonly features: ReadonlyMap<string, Signatures>;
    readonly complete: boolean;
}

function checkLocale(directory: string, sources: AppSources, templates: TemplateLookup, diagnostics: Diagnostics): void {
    const catalogs = new Set(entries(directory)
        .filter(entry => entry.isFile() && /^[^.].*\.json$/u.test(entry.name))
        .map(entry => entry.name.slice(0, -'.json'.length)));
    if (catalogs.delete('overrides')) {
        const file = join(directory, 'overrides.json');
        const overrides = readTranslations(file, diagnostics.error);
        if (overrides) checkOverrides(overrides, file, templates, diagnostics.error);
    }
    for (const namespace of catalogs) {
        const file = join(directory, `${namespace}.json`);
        const translated = readTranslations(file, diagnostics.error);
        const signatures = sources.features.get(namespace) ?? new Map();
        if (translated) checkTranslations(translated, { signatures, complete: sources.complete }, file, diagnostics);
    }
    for (const [namespace, signatures] of sources.features) {
        if (!catalogs.has(namespace)) reportMissing({}, signatures, join(directory, `${namespace}.json`), diagnostics.warn);
    }
}

function readTranslations(file: string, error: Report): Dictionary | undefined {
    return collectValidation(() => readDictionary(file, error), error);
}

function checkTranslations(translated: Dictionary, source: CatalogSource, file: string, diagnostics: Diagnostics): void {
    compareMessages(translated, source, file, diagnostics.error);
    reportMissing(translated, source.signatures, file, diagnostics.warn);
}

function platformSource(project: LocalizationProject, product: Product, diagnostics: Diagnostics): PlatformSource | undefined {
    let complete = true;
    const result = platformTemplates(project, product, message => {
        complete = false;
        diagnostics.error(message);
    });
    if (!result) {
        diagnostics.warn(`English templates for @cratis/${product} could not be resolved; skipping target and coverage comparisons.`);
        return undefined;
    }
    const signatures = readSignatures(result.messages, id => `English: ${id}`, diagnostics.error);
    return { signatures, complete, revision: result.revision };
}

export async function checkLocalization(project: LocalizationProject, diagnostics: Diagnostics): Promise<void> {
    if (project.languages.some(isBokmal) && needsNorwegianAlias(project)) {
        diagnostics.warn('localization.json: Bokmål is supported without a no alias. Add one if Norwegian no preferences should select Bokmål.');
    }
    let complete = true;
    const english = readEnglish(project, message => {
        complete = false;
        diagnostics.error(message);
    });
    if (complete) checkRevision(project, english, diagnostics);
    const features = new Map([...english.features].map(([namespace, feature]) => [namespace,
        readSignatures(feature.messages, id => `${english.messages.get(id)!.file}: ${id}`, diagnostics.error),
    ]));
    const catalogs = new Map<Product, PlatformSource | undefined>();
    function templates(product: Product) {
        if (!catalogs.has(product)) catalogs.set(product, platformSource(project, product, diagnostics));
        return catalogs.get(product);
    }
    checkAppTranslations(project, { features, complete }, templates, diagnostics);
    const packs = collectValidation(() => findPacks(project, diagnostics.warn), diagnostics.error) ?? [];
    for (const pack of packs) await checkPack(pack, templates, diagnostics);
}

async function checkPack(pack: InstalledPack, templates: TemplateLookup, diagnostics: Diagnostics): Promise<void> {
    let catalog: Awaited<ReturnType<typeof readPack>>;
    try {
        catalog = await readPack(pack);
    } catch (error) {
        if (!(error instanceof ValidationError)) throw error;
        diagnostics.error(error.message);
        return;
    }
    const source = templates(pack.product);
    compareMessages(catalog.messages, source, pack.name, diagnostics.error);
    if (!source) return;
    reportMissing(catalog.messages, source.signatures, pack.name, catalog.complete ? diagnostics.error : diagnostics.warn);
    if (source.revision !== undefined && catalog.revision !== source.revision) diagnostics.warn(`${pack.name}: English template revision mismatch.`);
}
