// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { mkdirSync, readFileSync, readdirSync, statSync, writeFileSync } from 'node:fs';
import { dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { createAliasResolver } from '../localeAliases.js';
import { canonicalLocale } from '../localeBase.js';

export class ValidationError extends Error {}

export function collectValidation<T>(action: () => T, report?: (message: string) => void): T | undefined {
    try {
        return action();
    } catch (error) {
        if (!(error instanceof ValidationError)) throw error;
        reportValidation(error, report);
        return undefined;
    }
}

function reportValidation(error: ValidationError, report?: (message: string) => void): void {
    if (!report) throw error;
    report(error.message);
}

export type Dictionary = Record<string, string>;

export interface LocalizationProject {
    readonly root: string;
    readonly config: Record<string, unknown>;
    readonly languages: readonly string[];
    readonly defaultLocale: string;
    readonly aliases: Readonly<Record<string, string>>;
    readonly generatedDir: string;
}

export interface EnglishCatalogs {
    readonly messages: ReadonlyMap<string, { message: string; file: string }>;
    readonly sizes: ReadonlyMap<string, number>;
    readonly features: ReadonlyMap<string, { files: ReadonlyMap<string, string[]>; messages: Dictionary }>;
}

export function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value);
}

export function fileExists(path: string): boolean {
    return statSync(path, { throwIfNoEntry: false })?.isFile() === true;
}

function isMissing(error: unknown): boolean {
    return isRecord(error) && error.code === 'ENOENT';
}

export function readText(file: string): string | undefined {
    try {
        return readFileSync(file, 'utf8');
    } catch (error) {
        if (!isMissing(error)) throw error;
        return undefined;
    }
}

export function readJson(file: string): unknown {
    return parseJson(readFileSync(file, 'utf8'), file);
}

function parseJson(text: string, file: string): unknown {
    try {
        return JSON.parse(text);
    } catch {
        throw new ValidationError(`${file}: invalid JSON.`);
    }
}

/** A directory entry, without exposing Node types in the published declarations. */
export interface DirectoryEntry {
    name: string;
    isFile(): boolean;
    isDirectory(): boolean;
}

export function entries(directory: string): DirectoryEntry[] {
    try {
        return readdirSync(directory, { withFileTypes: true }).sort((a, b) => a.name < b.name ? -1 : a.name === b.name ? 0 : 1);
    } catch (error) {
        if (!isMissing(error)) throw error;
        return [];
    }
}

export function writeText(file: string, text: string): void {
    if (readText(file) === text) return;
    mkdirSync(dirname(file), { recursive: true });
    writeFileSync(file, text);
}

export function writeJson(file: string, value: unknown): void {
    writeText(file, `${JSON.stringify(value, undefined, 2)}\n`);
}

export function dictionary(value: unknown, label: string): Dictionary {
    if (!isRecord(value) || !Object.values(value).every(entry => typeof entry === 'string')) {
        throw new ValidationError(`${label}: expected an object of full message IDs to strings.`);
    }
    return value as Dictionary;
}

export function readDictionary(file: string, report?: (message: string) => void): Dictionary {
    const text = readFileSync(file, 'utf8');
    const messages = dictionary(parseJson(text, file), file);
    // JSON.parse keeps only the last value. After verifying the flat shape, inspect the key tokens too.
    const seen = new Set<string>();
    for (const [, token, colon] of text.matchAll(/("(?:\\.|[^"\\])*")\s*(:)?/gu)) {
        if (!colon) continue;
        const id = JSON.parse(token) as string;
        if (seen.has(id)) reportValidation(new ValidationError(`Duplicate message ID ${id} in ${file}.`), report);
        seen.add(id);
    }
    return messages;
}

export function readProject(directory: string): LocalizationProject {
    const root = resolve(directory);
    const file = join(root, 'localization.json');
    const config = readJson(file);
    if (!isRecord(config)) throw new ValidationError(`${file}: expected a localization policy object.`);
    if (config.$schema !== undefined && typeof config.$schema !== 'string') throw new ValidationError(`${file}: expected $schema to be a string.`);
    const policy = readLanguages(config, file);
    const aliases = readPolicyAliases(config.aliases, file);
    requireSupportedAliasTargets(aliases, policy.languages, file);
    return { root, config, ...policy, aliases, generatedDir: generatedDirectory(root, config.generatedDir, file) };
}

export function readPolicyAliases(value: unknown, label: string): Readonly<Record<string, string>> {
    if (value === undefined) return {};
    if (!isRecord(value) || !Object.values(value).every(target => typeof target === 'string')) {
        throw new ValidationError(`${label}: aliases must map requested tags to language tags.`);
    }
    const aliases = value as Record<string, string>;
    try {
        createAliasResolver(aliases);
    } catch (error) {
        if (!(error instanceof RangeError)) throw error;
        throw new ValidationError(`${label}: ${error.message}`);
    }
    return aliases;
}

function requireSupportedAliasTargets(aliases: Readonly<Record<string, string>>, languages: readonly string[], file: string): void {
    const supported = new Set(languages.map(tag => tag.toLowerCase()));
    for (const [source, target] of Object.entries(aliases)) {
        if (!supported.has(target.toLowerCase())) {
            throw new ValidationError(`${file}: alias ${source} must target a supported language (${target}).`);
        }
    }
}

function readLanguages(config: Record<string, unknown>, file: string): Pick<LocalizationProject, 'languages' | 'defaultLocale'> {
    if (!Array.isArray(config.languages)) throw new ValidationError(`${file}: expected a languages array.`);
    const tagsByBase = new Map<string, string>();
    for (const tag of config.languages) {
        const canonical = typeof tag === 'string' ? canonicalLocale(tag) : undefined;
        if (!canonical) throw new ValidationError(`${file}: invalid language tag ${String(tag)}.`);
        const base = new Intl.Locale(canonical).baseName;
        const existing = tagsByBase.get(base);
        if (existing === canonical) throw new ValidationError(`${file}: languages must be distinct.`);
        if (existing !== undefined) {
            throw new ValidationError(`${file}: languages ${existing} and ${canonical} both resolve to ${base} after removing extensions and private-use subtags.`);
        }
        tagsByBase.set(base, canonical);
    }
    const languages = [...tagsByBase.values()];
    const fallback = typeof config.default === 'string' ? canonicalLocale(config.default) : undefined;
    if (!fallback || !languages.includes(fallback)) throw new ValidationError(`${file}: languages must include the default language.`);
    return { languages, defaultLocale: fallback };
}

function generatedDirectory(root: string, configured: unknown, file: string): string {
    const output = configured === undefined ? 'generated' : configured;
    if (typeof output !== 'string' || isAbsolute(output)) {
        throw new ValidationError(`${file}: generatedDir must be a relative directory inside the project.`);
    }
    const generatedDir = resolve(root, output);
    const first = relative(root, generatedDir).split(sep)[0];
    if (['', '..', 'locales', 'node_modules'].includes(first)) {
        throw new ValidationError(`${file}: generatedDir must be inside the project and outside locales and node_modules.`);
    }
    return generatedDir;
}

const ignoredDirectoryNames = new Set(['node_modules', '.git', '.yarn', '.ai-work']);

export function readEnglish(project: LocalizationProject, report?: (message: string) => void): EnglishCatalogs {
    const messages = new Map<string, { message: string; file: string }>();
    const sizes = new Map<string, number>();
    const features = new Map<string, { files: Map<string, string[]>; messages: Dictionary }>();
    function addMessage(id: string, message: string, file: string) {
        const namespace = /^app\.([A-Za-z0-9_-]+)\..+$/u.exec(id)?.[1];
        if (!namespace || namespace.toLowerCase() === 'overrides') {
            throw new ValidationError(`${file}: invalid app message ID ${id}; expected app.<feature>.<key>.`);
        }
        const previous = messages.get(id);
        if (previous) throw new ValidationError(`Duplicate message ID ${id} in ${previous.file} and ${file}.`);
        messages.set(id, { message, file });
        const feature = features.get(namespace) ?? { files: new Map(), messages: {} };
        const ids = feature.files.get(file) ?? [];
        ids.push(id);
        feature.files.set(file, ids);
        feature.messages[id] = message;
        features.set(namespace, feature);
    }
    const ignoredPaths = new Set([project.generatedDir, join(project.root, 'dist'), join(project.root, 'locales')]);
    for (const file of sourceFiles(project.root, ignoredPaths)) {
        const dictionary = collectValidation(() => readDictionary(file, report), report);
        if (!dictionary) continue;
        const authored = Object.entries(dictionary);
        sizes.set(file, authored.length);
        for (const [id, message] of authored) collectValidation(() => addMessage(id, message, file), report);
    }
    return { messages, features, sizes };
}

function* sourceFiles(directory: string, ignoredPaths: ReadonlySet<string>): Generator<string> {
    for (const entry of entries(directory)) {
        const path = join(directory, entry.name);
        if (ignoredPaths.has(path) || ignoredDirectoryNames.has(entry.name)) continue;
        if (entry.isDirectory()) yield* sourceFiles(path, ignoredPaths);
        if (entry.isFile() && entry.name === 'messages.en.json') yield path;
    }
}

export function localeChain(tag: string): string[] {
    const base = new Intl.Locale(tag).baseName;
    const tags = new Set([tag]);
    for (let candidate = base; candidate; candidate = candidate.split('-').slice(0, -1).join('-')) {
        tags.add(candidate);
    }
    return [...tags];
}

export function sortedDictionary(messages: Dictionary): Dictionary {
    return Object.fromEntries(Object.keys(messages).sort().map(id => [id, messages[id]]));
}
