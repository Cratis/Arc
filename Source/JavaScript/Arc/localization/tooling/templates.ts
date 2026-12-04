// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createHash } from 'node:crypto';
import { unlinkSync } from 'node:fs';
import { join } from 'node:path';
import { canonicalLocale } from '../localeBase.js';
import { messageArguments } from './messageArguments.js';
import { fileExists, isRecord, readDictionary, readJson, readPolicyAliases, sortedDictionary, ValidationError, writeJson, type EnglishCatalogs, type LocalizationProject } from './project.js';

export function sourceTemplateRevision(english: EnglishCatalogs): string {
    const content = [...english.messages.keys()].sort().map(id => [id, english.messages.get(id)!.message]);
    return createHash('sha256').update(JSON.stringify(content)).digest('hex');
}

export function exportTemplates(project: LocalizationProject, english: EnglishCatalogs): void {
    for (const [id, { message, file }] of english.messages) messageArguments(message, `${file}: ${id}`);
    const directory = join(project.root, 'locales', 'en');
    const revisionFile = join(directory, '.revision.json');
    const previous = fileExists(revisionFile) ? readJson(revisionFile) : undefined;
    const namespaces = [...english.features.keys()].sort();
    for (const namespace of namespaces) {
        writeJson(join(directory, `${namespace}.json`), sortedDictionary(english.features.get(namespace)!.messages));
    }
    const obsolete = previousNamespaces(previous).filter(namespace => !english.features.has(namespace));
    for (const file of obsolete.map(namespace => join(directory, `${namespace}.json`)).filter(fileExists)) unlinkSync(file);
    writeJson(revisionFile, { sourceTemplateRevision: sourceTemplateRevision(english), namespaces });
}

function previousNamespaces(metadata: unknown): string[] {
    if (!isRecord(metadata) || !Array.isArray(metadata.namespaces)) return [];
    return metadata.namespaces.filter((name: unknown): name is string => typeof name === 'string' && /^[A-Za-z0-9_-]+$/u.test(name));
}

export function isBokmal(tag: string): boolean {
    return tag === 'nb' || tag === 'nb-NO';
}

export function needsNorwegianAlias(project: LocalizationProject): boolean {
    return !project.languages.includes('no') && !Object.keys(project.aliases).some(tag => tag.toLowerCase() === 'no');
}

export function addLanguage(project: LocalizationProject, english: EnglishCatalogs, input: string): string | undefined {
    const tag = canonicalLocale(input);
    if (!tag) throw new ValidationError(`Invalid language tag ${input}.`);
    const policyFile = join(project.root, 'localization.json');
    const addedLanguage = !project.languages.includes(tag);
    const addedAlias = isBokmal(tag) && needsNorwegianAlias(project);
    const aliases = addedAlias ? readPolicyAliases({ ...project.aliases, no: tag }, policyFile) : project.aliases;
    for (const [id, { message, file }] of english.messages) messageArguments(message, `${file}: ${id}`);
    if (tag !== 'en') fillMissingTranslations(join(project.root, 'locales', tag), english);
    if (addedLanguage || addedAlias) {
        writeJson(policyFile, {
            ...project.config,
            ...(addedLanguage && { languages: [...project.languages, tag] }),
            ...(addedAlias && { aliases }),
        });
    }
    return addedAlias ? tag : undefined;
}

function fillMissingTranslations(directory: string, english: EnglishCatalogs): void {
    const translations = [...english.features.keys()].sort().map(namespace => {
        const file = join(directory, `${namespace}.json`);
        const existing = fileExists(file) ? readDictionary(file) : {};
        return { file, messages: sortedDictionary({ ...english.features.get(namespace)!.messages, ...existing }) };
    });
    for (const { file, messages } of translations) writeJson(file, messages);
}
