// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import * as nodeModule from 'node:module';
import { dirname, join } from 'node:path';
import { pathToFileURL } from 'node:url';
import semver from 'semver';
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
    const app = pathToFileURL(manifest);
    const tags = [...new Set(project.languages.flatMap(localeChain))].filter(tag => tag !== 'en').sort();
    return products.flatMap(product => {
        const packs = tags.map(tag => findPack(product, tag, dependencies, app)).filter(pack => pack !== undefined);
        reportFallbacks(project.languages, product, packs, report);
        return packs;
    });
}

export function findBuildPacks(project: LocalizationProject, report: Report): InstalledPack[] {
    const packs = findPacks(project, report);
    if (!packs.some(pack => pack.product === 'components')) return packs;
    const version = installedComponentsVersion(project.root);
    return packs.filter(pack =>
        pack.product === 'arc' || collectValidation(() => validateComponentsPack(pack, version), report) === true,
    );
}

function installedComponentsVersion(root: string): string | undefined {
    const manifest = resolveManifest('@cratis/components', pathToFileURL(join(root, 'package.json')));
    const data = manifest && readJson(manifest);
    const version = isRecord(data) ? data.version : undefined;
    return typeof version === 'string' && semver.valid(version) ? version : undefined;
}

function validateComponentsPack(pack: InstalledPack, version: string | undefined): true {
    if (!version) throw new ValidationError(`${pack.name}: skipped because the installed @cratis/components version could not be determined.`);
    const module = loadComponentsPack(pack);
    const range = componentsCoreRange(module.manifest, pack);
    if (!range) throw new ValidationError(`${pack.name}: invalid catalog pack manifest.`);
    if (!semver.satisfies(version, range)) {
        throw new ValidationError(`${pack.name}: skipped because @cratis/components ${version} is outside the pack's range ${range}.`);
    }
    dictionary(module.default, pack.name);
    return true;
}

function loadComponentsPack(pack: InstalledPack): Record<string, unknown> {
    let module: unknown;
    try {
        // Components packs are synchronous ES modules, so Vite can keep using the synchronous build API.
        module = nodeModule.createRequire(import.meta.url)(pack.entry);
    } catch {
        throw new ValidationError(`${pack.name}: could not load the catalog pack at build time.`);
    }
    if (!isRecord(module)) throw new ValidationError(`${pack.name}: expected a catalog pack module.`);
    return module;
}

function componentsCoreRange(manifest: unknown, pack: InstalledPack): string | undefined {
    if (!isPackManifest(manifest, pack)) return undefined;
    const range = manifest.coreRange;
    return range.trim() && semver.validRange(range) ? range : undefined;
}

function findPack(product: Product, tag: string, dependencies: object, app: URL): InstalledPack | undefined {
    const name = `@cratis/${product}.locale.${tag.toLowerCase()}`;
    if (!Object.hasOwn(dependencies, name)) return undefined;
    const manifest = resolveManifest(name, app);
    if (!manifest) return undefined;
    const data = readJson(manifest);
    const target = isRecord(data) ? packEntry(data) : undefined;
    return target ? { product, tag, name, entry: join(dirname(manifest), target) } : undefined;
}

// Resolve the package root export with the same conditions as the generated dynamic import.
const importConditions = ['import', 'node', 'default'];

function packEntry(data: Record<string, unknown>): string | undefined {
    if (!Object.hasOwn(data, 'exports')) return typeof data.main === 'string' ? data.main : 'index.js';
    return exportTarget(data.exports, true);
}

function exportTarget(exports: unknown, root: boolean): string | undefined {
    if (typeof exports === 'string') return exports;
    if (Array.isArray(exports)) return exports.map(value => exportTarget(value, false)).find(value => value !== undefined);
    if (!isRecord(exports)) return undefined;
    if (root && Object.keys(exports).some(key => key.startsWith('.'))) return exportTarget(exports['.'], false);
    const match = Object.entries(exports).find(([condition, value]) => importConditions.includes(condition) && exportTarget(value, false) !== undefined);
    return match ? exportTarget(match[1], false) : undefined;
}

function reportFallbacks(languages: readonly string[], product: Product, packs: readonly InstalledPack[], report: Report): void {
    for (const tag of languages.filter(tag => tag !== 'en').sort()) {
        const chain = localeChain(tag);
        if (!packs.some(pack => chain.includes(pack.tag))) report(`${tag}: no installed @cratis/${product} language pack; English fallback.`);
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

interface PackManifest {
    coreRange: string;
    coverage: 'complete' | 'partial';
    sourceTemplateRevision?: unknown;
}

function isPackManifest(manifest: unknown, pack: InstalledPack): manifest is PackManifest {
    return isRecord(manifest) && matchesPackIdentity(manifest, pack) && typeof manifest.coreRange === 'string'
        && (pack.product !== 'arc' || typeof manifest.sourceTemplateRevision === 'string');
}

function matchesPackIdentity(manifest: Record<string, unknown>, pack: InstalledPack): boolean {
    return manifest.product === `@cratis/${pack.product}` && manifest.locale === pack.tag && manifest.catalogFormat === 'icu-mf1'
        && (manifest.coverage === 'complete' || manifest.coverage === 'partial');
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
        if (templates) return { ...templates, revision: product === 'arc' ? templates.revision ?? arcCatalogTemplateRevision : undefined };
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
