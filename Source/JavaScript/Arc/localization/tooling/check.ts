// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { join } from 'node:path';
import { canonicalLocale } from '../localeBase.js';
import { messageArguments } from './messageArguments.js';
import { findPacks, platformTemplates, readPack, type InstalledPack, type PlatformTemplates, type Product, type Report } from './packs.js';
import { entries, fileExists, isRecord, readDictionary, readJson, ValidationError, type Dictionary, type EnglishCatalogs, type LocalizationProject } from './project.js';
import { sourceTemplateRevision } from './templates.js';

type TemplateLookup = (product: Product) => PlatformTemplates | undefined;

function compareMessages(translated: Dictionary, english: Dictionary | undefined, label: string): void {
    for (const id of Object.keys(translated).sort()) compareMessage(id, translated[id], english, label);
}

function compareMessage(id: string, translated: string, english: Dictionary | undefined, label: string): void {
    const actual = messageArguments(translated, `${label}: ${id}`);
    if (!english) return;
    if (!Object.hasOwn(english, id)) throw new ValidationError(`${label}: unknown message ID ${id}.`);
    const expected = messageArguments(english[id], `English: ${id}`);
    if (actual.size !== expected.size || [...expected].some(([arg, use]) => actual.get(arg)?.shape !== use.shape)) {
        throw new ValidationError(`${label}: ${id} changed placeholder names or types compared with English.`);
    }
}

function reportMissing(translated: Dictionary, english: Dictionary, label: string, report: Report): void {
    const missing = Object.keys(english).sort().filter(id => !Object.hasOwn(translated, id));
    if (missing.length > 0) report(`${label}: missing entries: ${missing.join(', ')}.`);
}

function checkRevision(project: LocalizationProject, english: EnglishCatalogs, warn: Report): void {
    const file = join(project.root, 'locales', 'en', '.revision.json');
    if (!fileExists(file)) return;
    const metadata = readJson(file);
    if (!isRecord(metadata) || typeof metadata.sourceTemplateRevision !== 'string') {
        throw new ValidationError(`${file}: expected a sourceTemplateRevision string.`);
    }
    if (metadata.sourceTemplateRevision !== sourceTemplateRevision(english)) {
        warn(`${file}: English template revision mismatch. Run cratis-l10n export to refresh the templates.`);
    }
}

function checkOverrides(overrides: Dictionary, file: string, templates: TemplateLookup): void {
    for (const [id, message] of Object.entries(overrides)) {
        const product = /^((?:arc|components))\..+$/u.exec(id)?.[1] as Product | undefined;
        if (!product) throw new ValidationError(`${file}: override ${id} must target an arc.* or components.* ID.`);
        compareMessage(id, message, templates(product)?.messages, file);
    }
}

function checkAppTranslations(project: LocalizationProject, english: EnglishCatalogs, templates: TemplateLookup, warn: Report): void {
    const locales = join(project.root, 'locales');
    const configured = new Set(project.languages.filter(tag => tag !== 'en'));
    const authored = entries(locales).filter(entry => entry.isDirectory() && entry.name !== 'en' && !entry.name.startsWith('.'));
    for (const { name } of authored) {
        if (canonicalLocale(name) !== name) throw new ValidationError(`${join(locales, name)}: expected a canonical language tag.`);
        configured.add(name);
    }
    for (const tag of [...configured].sort()) checkLocale(join(locales, tag), english, templates, warn);
}

function checkLocale(directory: string, english: EnglishCatalogs, templates: TemplateLookup, warn: Report): void {
    const files = entries(directory).filter(entry => entry.isFile() && /^[^.].*\.json$/u.test(entry.name));
    const seen = new Set<string>();
    for (const { name } of files) {
        const file = join(directory, name);
        const translated = readDictionary(file);
        if (name === 'overrides.json') {
            checkOverrides(translated, file, templates);
            continue;
        }
        const namespace = name.slice(0, -'.json'.length);
        seen.add(namespace);
        const feature = english.features.get(namespace)?.messages ?? {};
        compareMessages(translated, feature, file);
        reportMissing(translated, feature, file, warn);
    }
    for (const [namespace, feature] of english.features) {
        if (!seen.has(namespace)) reportMissing({}, feature.messages, join(directory, `${namespace}.json`), warn);
    }
}

export async function checkLocalization(project: LocalizationProject, english: EnglishCatalogs, warn: Report): Promise<void> {
    for (const [id, { message, file }] of english.messages) messageArguments(message, `${file}: ${id}`);
    checkRevision(project, english, warn);
    const catalogs = new Map<Product, PlatformTemplates | undefined>();
    function templates(product: Product) {
        if (!catalogs.has(product)) {
            const result = platformTemplates(project, product);
            if (!result) warn(`English templates for @cratis/${product} could not be resolved; skipping target and coverage comparisons.`);
            catalogs.set(product, result);
        }
        return catalogs.get(product);
    }
    checkAppTranslations(project, english, templates, warn);
    for (const pack of findPacks(project, warn)) await checkPack(pack, templates, warn);
}

async function checkPack(pack: InstalledPack, templates: TemplateLookup, warn: Report): Promise<void> {
    const catalog = await readPack(pack);
    const source = templates(pack.product);
    compareMessages(catalog.messages, source?.messages, pack.name);
    if (!source) return;
    const fail = (message: string) => { throw new ValidationError(message); };
    reportMissing(catalog.messages, source.messages, pack.name, catalog.complete ? fail : warn);
    if (source.revision !== undefined && catalog.revision !== source.revision) warn(`${pack.name}: English template revision mismatch.`);
}
