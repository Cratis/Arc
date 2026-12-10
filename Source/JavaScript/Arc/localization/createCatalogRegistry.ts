// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { IntlMessageFormat } from 'intl-messageformat';
import commands from './locales/en/commands.json' with { type: 'json' };
import validation from './locales/en/validation.json' with { type: 'json' };
import { isMessageScalar } from '../resultFeedback.js';
import type { ValidationMessageArguments } from '../validation/ValidationResult.js';
import { arcCatalogTemplateRevision, checkPackForCore, isCatalogPack, isCatalogPackCandidate, type CatalogCore, type CatalogDiagnostic, type CatalogPack, type MessageCatalog } from './catalogPack.js';
import { arcCoreVersion } from './coreVersion.js';
import { canonicalLocale, localeBase } from './localeBase.js';
import { normalizeIcuApostrophes } from './normalizeIcuApostrophes.js';

type CatalogData = MessageCatalog | CatalogPack;
type CatalogLoader = () => CatalogData | { readonly default: CatalogData } | Promise<CatalogData | { readonly default: CatalogData }>;

/** An English app dictionary, a language pack, or a map of tags to app dictionaries or pack loaders. */
export type CatalogRegistration = CatalogData | Readonly<Record<string, CatalogLoader>>;

/** Options for a registry owned by one application root. */
export interface CatalogRegistryOptions {
    readonly default: string;
    readonly catalog?: readonly CatalogRegistration[];
    /** Installed versions used to check packs for products other than Arc. */
    readonly products?: Readonly<Record<string, string>>;
    readonly onDiagnostic?: (diagnostic: CatalogDiagnostic) => void;
}

/** A translator bound to a resolved catalog snapshot. */
export interface CatalogTranslator {
    /** Format an ID, returning undefined if no catalog contains a renderable template. */
    t(id: string, values?: ValidationMessageArguments): string | undefined;
    /** Format an ID with the language of the catalog that supplied its template. */
    tWithLocale?(id: string, values?: ValidationMessageArguments): { readonly text: string; readonly locale: string } | undefined;
}

/** Loads only the catalogs needed for a requested language and its fallbacks. */
export interface CatalogRegistry {
    load(tag: string): Promise<CatalogTranslator>;
}

interface CatalogLayer {
    readonly locale: string;
    readonly pack: boolean;
    format(id: string, values: ValidationMessageArguments): string | undefined;
}

type LoadLayer = () => Promise<CatalogLayer | undefined>;

/**
 * Creates an independent catalog registry without selecting a language or mutating process-wide state.
 * At any one tag, app dictionaries win over packs and later registrations win within each group.
 */
export function createCatalogRegistry(options: CatalogRegistryOptions): CatalogRegistry {
    return createCatalogRegistryForCore(options, { version: arcCoreVersion, templateRevision: arcCatalogTemplateRevision });
}

/**
 * Creates a registry that checks packs against the given core instead of this package's own.
 * Not part of the public catalog entry point; the shared conformance cases name their own core.
 */
export function createCatalogRegistryForCore(options: CatalogRegistryOptions, core: CatalogCore): CatalogRegistry {
    const registrations = new Map<string, LoadLayer[]>();
    const report = options.onDiagnostic ?? ((diagnostic: CatalogDiagnostic) => console.warn(diagnostic.message));
    const english = createLayer('en', { ...commands, ...validation }, true);
    const host = { ...core, products: options.products };

    function loadPack(data: unknown, locale: string): CatalogLayer | undefined {
        if (!isCatalogPack(data)) {
            report({ severity: 'error', message: `Arc refused a malformed catalog pack for ${locale}.` });
            return undefined;
        }
        if (data.manifest.product !== '@cratis/arc' && Object.keys(data.messages).some(id => id.startsWith('arc.'))) {
            report({ severity: 'warning', message: `The ${locale} ${data.manifest.product} catalog pack supplies arc.* keys, which Arc does not version-check for that product and which can shadow an Arc pack.` });
        }
        return checkPackForCore(data.manifest, host, locale, report) ? createLayer(locale, data.messages, true) : undefined;
    }

    function register(tag: string, loader: CatalogLoader) {
        const locale = catalogLocale(tag);
        if (!locale) {
            report({ severity: 'error', message: `Arc refused a catalog registration for invalid locale ${tag}.` });
            return;
        }
        let pending: ReturnType<LoadLayer> | undefined;
        const load = () => pending ??= Promise.resolve().then(loader).then(module => {
            const data = 'default' in module && typeof module.default === 'object' ? module.default : module as CatalogData;
            return isCatalogPackCandidate(data) ? loadPack(data, locale) : createLayer(locale, data as MessageCatalog, false);
        }).catch((error: unknown) => {
            pending = undefined;
            throw error;
        });
        const existing = registrations.get(locale) ?? [];
        registrations.set(locale, [load, ...existing]);
    }

    for (const registration of options.catalog ?? []) {
        if (isCatalogPack(registration)) {
            register(registration.manifest.locale, () => registration);
        } else if (isCatalogPackCandidate(registration)) {
            report({ severity: 'error', message: 'Arc refused a malformed catalog pack.' });
        } else if (isLoaderMap(registration)) {
            for (const [tag, loader] of Object.entries(registration)) register(tag, loader);
        } else {
            register('en', () => registration);
        }
    }

    return {
        async load(tag) {
            const chain = new Set([...parents(tag), ...parents(options.default), 'en']);
            const locales = await Promise.all([...chain].map(async locale => {
                const layers = (await Promise.all((registrations.get(locale) ?? []).map(load => load())))
                    .filter(layer => layer !== undefined);
                return [...layers.filter(layer => !layer.pack), ...layers.filter(layer => layer.pack)];
            }));
            const layers = [...locales.flat(), english];
            const tWithLocale: NonNullable<CatalogTranslator['tWithLocale']> = (id, values) => {
                const args = scalarArguments(values);
                for (const layer of layers) {
                    const text = layer.format(id, args);
                    if (text !== undefined) return { text, locale: layer.locale };
                }
                return undefined;
            };
            return { t: (id, values) => tWithLocale(id, values)?.text, tWithLocale };
        },
    };
}

function isLoaderMap(registration: CatalogRegistration): registration is Readonly<Record<string, CatalogLoader>> {
    return Object.values(registration).some(value => typeof value === 'function');
}

function catalogLocale(tag: string): string | undefined {
    const base = localeBase(tag);
    return base && canonicalLocale(base);
}

function parents(tag: string): string[] {
    const locales: string[] = [];
    let locale = catalogLocale(tag);
    while (locale) {
        locales.push(locale);
        const separator = locale.lastIndexOf('-');
        if (separator < 0) break;
        locale = locale.slice(0, separator);
    }
    return locales;
}

function createLayer(locale: string, messages: MessageCatalog, pack: boolean): CatalogLayer {
    const templates = new Map(Object.entries(messages));
    const compiled = new Map<string, IntlMessageFormat | undefined>();
    return {
        locale,
        pack,
        format(id, values) {
            try {
                const template = templates.get(id);
                if (typeof template !== 'string') return undefined;
                const formatter = compiled.get(id) ?? (compiled.has(id) ? undefined : new IntlMessageFormat(normalizeIcuApostrophes(template), locale, undefined, { ignoreTag: true }));
                compiled.set(id, formatter);
                const rendered = formatter?.format(values);
                return typeof rendered === 'string' ? rendered : undefined;
            } catch {
                // An invalid template never blocks lower-priority copy. Missing values can vary by call.
                if (!compiled.has(id)) compiled.set(id, undefined);
                return undefined;
            }
        },
    };
}

function scalarArguments(values?: ValidationMessageArguments): ValidationMessageArguments {
    const scalars: Record<string, string | number> = Object.create(null);
    for (const [name, value] of Object.entries(values ?? {})) {
        if (isMessageScalar(value)) scalars[name] = typeof value === 'boolean' ? String(value) : value;
    }
    return scalars;
}
