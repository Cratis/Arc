// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as nodeModule from 'node:module';
import { dirname, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { arcCatalogTemplateRevision } from '../catalogPack.js';
import { collectValidation, dictionary, entries, fileExists, isRecord, localeChain, readDictionary, readJson, ValidationError, type Dictionary, type LocalizationProject } from './project.js';

export const products = ['arc', 'components'] as const;
export type Product = typeof products[number];
export type Report = (message: string) => void;

export interface InstalledPack {
    product: Product;
    tag: string;
    name: string;
    entry: string;
}

export function requireLocalizationNode(): void {
    if (typeof nodeModule.registerHooks !== 'function' || typeof nodeModule.findPackageJSON !== 'function') {
        throw new Error('Arc localization tooling requires Node.js 22.15+ on the 22.x line, 23.5+ on the 23.x line, or 24 and later.');
    }
}

export function findPacks(project: LocalizationProject, report: Report): InstalledPack[] {
    const manifest = join(project.root, 'package.json');
    const data = fileExists(manifest) ? readJson(manifest) : undefined;
    const dependencies = isRecord(data) && isRecord(data.dependencies) ? data.dependencies : {};
    const resolve = nodeModule.createRequire(manifest).resolve;
    const tags = [...new Set(project.languages.flatMap(localeChain))].filter(tag => tag !== 'en').sort();
    return products.flatMap(product => {
        const packs = tags.map(tag => findPack(product, tag, dependencies, resolve)).filter(pack => pack !== undefined);
        reportFallbacks(project.languages, product, packs, report);
        return packs;
    });
}

function findPack(product: Product, tag: string, dependencies: object, resolve: NodeJS.RequireResolve): InstalledPack | undefined {
    const name = `@cratis/${product}.locale.${tag.toLowerCase()}`;
    if (!Object.hasOwn(dependencies, name)) return undefined;
    try {
        return { product, tag, name, entry: resolvePackImport(name, resolve) };
    } catch (error) {
        if (!notInstalled(error)) throw error;
        return undefined;
    }
}

function reportFallbacks(languages: readonly string[], product: Product, packs: readonly InstalledPack[], report: Report): void {
    for (const tag of languages.filter(tag => tag !== 'en').sort()) {
        const chain = localeChain(tag);
        if (!packs.some(pack => chain.includes(pack.tag))) report(`${tag}: no installed @cratis/${product} language pack; English fallback.`);
    }
}

function resolvePackImport(name: string, resolve: NodeJS.RequireResolve): string {
    // Resolve from the app, with the same export condition as the generated dynamic import.
    const hook = nodeModule.registerHooks({
        resolve(specifier, context, nextResolve) {
            return nextResolve(specifier, {
                ...context,
                conditions: [...context.conditions].map(condition => condition === 'require' ? 'import' : condition),
            });
        },
    });
    try {
        return resolve(name);
    } finally {
        hook.deregister();
    }
}

function notInstalled(error: unknown): boolean {
    return isRecord(error) && ['MODULE_NOT_FOUND', 'ERR_MODULE_NOT_FOUND', 'ERR_PACKAGE_PATH_NOT_EXPORTED'].includes(String(error.code));
}

export async function readPack(pack: InstalledPack) {
    const module: unknown = await import(pathToFileURL(pack.entry).href);
    if (!isRecord(module)) throw new ValidationError(`${pack.name}: expected a catalog pack module.`);
    const data = isRecord(module.default) && isRecord(module.default.manifest) ? module.default : module;
    const manifest = data.manifest;
    if (!isPackManifest(manifest, pack)) throw new ValidationError(`${pack.name}: invalid catalog pack manifest.`);
    return {
        messages: dictionary(data === module ? data.default : data.messages, pack.name),
        revision: manifest.sourceTemplateRevision,
        complete: manifest.coverage === 'complete',
    };
}

function isPackManifest(manifest: unknown, pack: InstalledPack): manifest is { sourceTemplateRevision: string; coverage: string } {
    if (!isRecord(manifest)) return false;
    const expected = { product: `@cratis/${pack.product}`, locale: pack.tag, catalogFormat: 'icu-mf1' };
    const matchesIdentity = Object.entries(expected).every(([key, value]) => manifest[key] === value);
    const hasMetadata = ['coreRange', 'sourceTemplateRevision'].every(key => typeof manifest[key] === 'string');
    return matchesIdentity && hasMetadata && ['complete', 'partial'].includes(manifest.coverage as string);
}

interface PlatformTemplates {
    messages: Dictionary;
    revision?: string;
}

export function platformTemplates(project: LocalizationProject, product: Product, error: Report): PlatformTemplates | undefined {
    const app = pathToFileURL(join(project.root, 'package.json'));
    // The bin itself ships Arc's templates; an app need not be a Node workspace to use them.
    const ownManifest = () => product === 'arc' ? nodeModule.createRequire(import.meta.url).resolve('@cratis/arc/package.json') : undefined;
    const manifest = resolveManifest(`@cratis/${product}`, app) ?? ownManifest();
    if (!manifest) return undefined;
    for (const name of ['localization', 'Localization']) {
        const templates = readTemplates(join(dirname(manifest), name, 'locales', 'en'), error);
        if (templates) return { ...templates, revision: templates.revision ?? (product === 'arc' ? arcCatalogTemplateRevision : undefined) };
    }
    return undefined;
}

function resolveManifest(name: string, app: URL): string | undefined {
    try {
        return nodeModule.findPackageJSON(name, app);
    } catch (error) {
        if (!notInstalled(error)) throw error;
        return undefined;
    }
}

function readTemplates(directory: string, error: Report): PlatformTemplates | undefined {
    const files = entries(directory).filter(entry => entry.isFile() && isCatalogFile(entry.name));
    if (files.length === 0) return undefined;
    const messages = Object.fromEntries(files.flatMap(({ name }) => {
        const catalog = collectValidation(() => readDictionary(join(directory, name), error), error);
        return Object.entries(catalog ?? {});
    }));
    const revisionFile = join(directory, '.revision.json');
    const metadata = fileExists(revisionFile) ? collectValidation(() => readJson(revisionFile), error) : undefined;
    const revision = isRecord(metadata) && typeof metadata.sourceTemplateRevision === 'string' ? metadata.sourceTemplateRevision : undefined;
    return { messages, revision };
}

function isCatalogFile(name: string): boolean {
    return !name.startsWith('.') && name.endsWith('.json');
}
