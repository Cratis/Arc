// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { dirname, join, relative, resolve, sep } from 'node:path';
import { createPathsMatcher, getTsconfig, type PathsMatcher } from 'get-tsconfig';
import { accessorNames } from './accessors.js';
import { entries, isRecord, readText, ValidationError, type EnglishCatalogs, type LocalizationProject } from './project.js';
import type { Report } from './packs.js';

const sourceExtensions = /\.(?:[cm]?[jt]s|[jt]sx)$/u;
const skippedDirectories = new Set(['node_modules', '.git', '.yarn', '.ai-work', 'dist']);
// A t('app.x.y') call, including translator.t(...) and locale.t(...). Dynamic ids (with ${) are skipped.
const translateCall = /\bt\(\s*(['"`])(app\.[^'"`$\s]+)\1/gu;
// Any string literal that is exactly an app message ID counts as a use, so ids held in constants stay "used".
const idLiteral = /(['"`])(app\.[A-Za-z0-9_-]+\.[^'"`$\s]+)\1/gu;
const accessorImport = /\bimport\s*(?:[\w$]+\s*,\s*)?(?:\{([^{}]*)\}|\*\s+as\s+([\w$]+))\s*from\s*(['"])([^'"\r\n]+)\3/gu;
const relativeSpecifier = /^\.{1,2}\//u;
const moduleExtension = /\.[jt]s$/u;
const importBinding = /^\s*([\w$]+)(?:\s+as\s+([\w$]+))?\s*$/u;
const accessorCall = /(?<![\w$.])([\w$]+(?:\s*\.\s*[\w$]+)*)\s*\(/gu;

/** How unused message IDs are reported. */
export type UnusedPolicy = false | 'warn' | 'error';

/** The usage settings read from the `usage` object of localization.json. */
export interface UsageOptions {
    /** Project-relative glob patterns of source files to scan. Defaults to every source file. */
    readonly include: readonly string[];
    /** Project-relative glob patterns excluded from the scan, for example specs. */
    readonly exclude: readonly string[];
    /** Whether to report English IDs no scanned file references, as a warning or an error. */
    readonly unused: UnusedPolicy;
}

function stringList(value: unknown, name: string, file: string): readonly string[] {
    if (value === undefined) return [];
    if (!Array.isArray(value) || value.some(item => typeof item !== 'string')) {
        throw new ValidationError(`${file}: expected usage.${name} to be an array of glob patterns.`);
    }
    return value as string[];
}

/** Reads the optional `usage` settings of the policy file. Usage checking itself is enabled by `check --usage`. */
export function readUsageOptions(project: LocalizationProject): UsageOptions {
    const file = join(project.root, 'localization.json');
    const usage = project.config.usage;
    if (usage !== undefined && !isRecord(usage)) throw new ValidationError(`${file}: expected usage to be an object.`);
    const unused = usage?.unused;
    if (unused !== undefined && unused !== false && unused !== 'warn' && unused !== 'error') {
        throw new ValidationError(`${file}: expected usage.unused to be false, "warn" or "error".`);
    }
    return {
        include: stringList(usage?.include, 'include', file),
        exclude: stringList(usage?.exclude, 'exclude', file),
        unused: unused ?? false,
    };
}

/** Converts a glob (`**`, `*`, `?`) over forward-slash paths into an anchored expression. */
export function globToRegExp(glob: string): RegExp {
    let source = '';
    for (let index = 0; index < glob.length; index++) {
        const char = glob[index];
        if (char === '*' && glob[index + 1] === '*') {
            const slash = glob[index + 2] === '/';
            source += slash ? '(?:.*/)?' : '.*';
            index += slash ? 2 : 1;
        } else if (char === '*') source += '[^/]*';
        else if (char === '?') source += '[^/]';
        else source += char.replace(/[.+^${}()|[\]\\]/gu, '\\$&');
    }
    return new RegExp(`^${source}$`, 'u');
}

function* sourceFiles(directory: string, ignored: ReadonlySet<string>): Generator<string> {
    for (const entry of entries(directory)) {
        const path = join(directory, entry.name);
        if (ignored.has(path) || skippedDirectories.has(entry.name)) continue;
        if (entry.isDirectory()) yield* sourceFiles(path, ignored);
        else if (entry.isFile() && sourceExtensions.test(entry.name)) yield path;
    }
}

function lineOf(text: string, index: number): number {
    let line = 1;
    for (let position = text.indexOf('\n'); position !== -1 && position < index; position = text.indexOf('\n', position + 1)) line++;
    return line;
}

interface UsageSource {
    readonly file: string;
    readonly text: string;
}

interface GeneratedAccessors {
    readonly path: string;
    readonly ids: ReadonlyMap<string, string>;
    readonly matchPaths: PathsMatcher | null;
}

function generatedAccessors(project: LocalizationProject, english: EnglishCatalogs, options: UsageOptions): GeneratedAccessors | undefined {
    if (options.unused === false) return undefined;
    const ids = new Map<string, string>();
    for (const id of english.messages.keys()) {
        const { name, path } = accessorNames(id);
        ids.set(name, id);
        ids.set(['m', ...path].join('.'), id);
    }
    const tsconfig = getTsconfig(project.root);
    return { path: join(project.generatedDir, 'messages'), ids, matchPaths: tsconfig && createPathsMatcher(tsconfig) };
}

function importsGeneratedModule(directory: string, specifier: string, accessors: GeneratedAccessors): boolean {
    if (relativeSpecifier.test(specifier)) {
        return resolve(directory, specifier.replace(moduleExtension, '')) === accessors.path;
    }
    return accessors.matchPaths?.(specifier).some(path => resolve(path.replace(moduleExtension, '')) === accessors.path) ?? false;
}

function importedAccessors(source: UsageSource, accessors: GeneratedAccessors): ReadonlyMap<string, string | null> {
    const directory = dirname(source.file);
    const bindings = new Map<string, string | null>();
    for (const [, names, namespace, , specifier] of source.text.matchAll(accessorImport)) {
        if (!importsGeneratedModule(directory, specifier, accessors)) continue;
        if (namespace) {
            bindings.set(namespace, null); // A namespace already qualifies the exported accessor name.
            continue;
        }
        for (const name of names.split(',')) {
            const binding = importBinding.exec(name);
            if (binding) bindings.set(binding[2] ?? binding[1], binding[1]);
        }
    }
    return bindings;
}

function* accessorReferences(source: UsageSource, accessors: GeneratedAccessors): Generator<string> {
    const bindings = importedAccessors(source, accessors);
    if (bindings.size === 0) return;
    for (const [, expression] of source.text.matchAll(accessorCall)) {
        const [local, ...members] = expression.split(/\s*\.\s*/u);
        const exported = bindings.get(local);
        if (exported === undefined) continue;
        if (exported !== null) members.unshift(exported);
        const id = accessors.ids.get(members.join('.'));
        if (id) yield id;
    }
}

function* messageReferences(source: UsageSource, accessors?: GeneratedAccessors): Generator<string> {
    for (const match of source.text.matchAll(idLiteral)) yield match[2];
    if (accessors) yield* accessorReferences(source, accessors);
}

/**
 * Checks that every `t('app.…')` call in the selected source files uses an ID the default-language catalog defines.
 * Optionally reports defined IDs that no selected file references.
 */
export function checkUsage(
    project: LocalizationProject,
    english: EnglishCatalogs,
    options: UsageOptions,
    diagnostics: { readonly error: Report; readonly warn: Report },
): void {
    const include = (options.include.length > 0 ? options.include : ['**']).map(globToRegExp);
    const exclude = options.exclude.map(globToRegExp);
    const referenced = new Set<string>();
    const accessors = generatedAccessors(project, english, options);
    const ignored = new Set([project.generatedDir, join(project.root, 'locales')]);
    for (const file of sourceFiles(project.root, ignored)) {
        const path = relative(project.root, file).split(sep).join('/');
        if (!include.some(pattern => pattern.test(path)) || exclude.some(pattern => pattern.test(path))) continue;
        const text = readText(file);
        if (text === undefined) continue;
        for (const id of messageReferences({ file, text }, accessors)) referenced.add(id);
        for (const match of text.matchAll(translateCall)) {
            if (!english.messages.has(match[2])) {
                diagnostics.error(`${path}:${lineOf(text, match.index)}: t('${match[2]}') uses a message ID that the ${project.defaultLocale} catalog does not define.`);
            }
        }
    }
    if (options.unused === false) return;
    const report = options.unused === 'error' ? diagnostics.error : diagnostics.warn;
    for (const [id, { file }] of english.messages) {
        if (!referenced.has(id)) report(`${relative(project.root, file).split(sep).join('/')}: message ID ${id} is not referenced by the scanned source files.`);
    }
}
