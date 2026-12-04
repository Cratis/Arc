// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { canonicalLocale, localeBase } from './localeBase.js';
import { createLocaleMatcher } from './localeTag.js';
import { formatPreference, localePreferences } from './localePreferences.js';
import { warnInvalidFormatLocale, warnUnsupportedLocale } from './localizationDiagnostics.js';
import type { LocaleRequest } from './requestLocale.js';
import type { CatalogRegistry, CatalogTranslator } from './createCatalogRegistry.js';

export type { LocaleRequest } from './requestLocale.js';

/** The UI language and independent regional formatting preference. */
export interface LocaleSnapshot {
    readonly locale: string;
    readonly supported: readonly string[];
    readonly formatLocale: string;
    /** Formats against the catalogs loaded for this snapshot. Omitted from JSON. */
    readonly t?: CatalogTranslator['t'];
    /** Formats against the loaded catalogs and reports the provenance of the template. Omitted from JSON. */
    readonly tWithLocale?: CatalogTranslator['tWithLocale'];
}

export interface LocaleStore {
    /** Indicates a server request even when the render environment exposes a window. */
    readonly requestScoped?: boolean;
    getSnapshot(): LocaleSnapshot;
    getServerSnapshot(): LocaleSnapshot;
    subscribe(listener: () => void): () => void;
    setLocale(tag: string): void;
    setLanguage?(tag: string): Promise<boolean>;
    /** Sets the regional formatting locale. `undefined` follows the UI language. */
    setFormatLocale?(tag?: string): void;
}

/** Runtime locale actions and translation; also the token for injection under an Arc root. */
export class LocaleService implements CatalogTranslator {
    constructor(private readonly getStore: () => LocaleStore | undefined) {}

    async setLanguage(tag: string): Promise<boolean> {
        const store = this.getStore();
        if (store?.setLanguage) return store.setLanguage(tag);
        store?.setLocale(tag);
        return store?.getSnapshot().locale === tag;
    }

    t(id: string, values?: Parameters<CatalogTranslator['t']>[1]): string | undefined {
        return this.getStore()?.getSnapshot().t?.(id, values);
    }
}

export interface LanguageStore extends LocaleStore, CatalogTranslator {
    setLanguage(tag: string): Promise<boolean>;
    /** Resolves once the initial and hydration catalogs have loaded, or false on failure or if the initial selection is superseded. */
    readonly ready: Promise<boolean>;
}

/** The store {@link createLocale} returns, which always supports changing the regional format. */
export type FormattableLanguageStore = LanguageStore & { setFormatLocale(tag?: string): void };

export interface LocaleOptions {
    readonly supported?: readonly string[];
    readonly defaultLocale?: string;
    readonly fallbackLocale?: string;
    readonly catalogue?: { readonly locales: readonly string[]; readonly fallbackLocale: string };
    readonly storageKey?: string;
    readonly formatLocale?: string;
    /** Browser only. Remembers the `setFormatLocale` choice in local storage under this key. */
    readonly formatStorageKey?: string;
    readonly detectBrowserLanguage?: boolean;
    readonly aliases?: Readonly<Record<string, string>>;
    /** An application or signed-in profile's selected UI language. */
    readonly initialLocale?: string;
    readonly catalogRegistry?: CatalogRegistry;
    /** Called with the matched tag after a user-initiated change commits. */
    readonly onChange?: (tag: string) => void;
    /** Reads and writes the ASP.NET Core culture cookie instead of requiring local storage. */
    readonly cookie?: boolean;
    /** Server only: the headers for this request. Cookie mode checks Cookie before Accept-Language. */
    readonly request?: LocaleRequest;
    /** Client only: the serialized locale snapshot from the server's render. */
    readonly hydration?: Pick<LocaleSnapshot, 'locale'> & Partial<Pick<LocaleSnapshot, 'formatLocale'>>;
}

function requireLocale(tag: string): string {
    const canonical = canonicalLocale(tag);
    if (!canonical) throw new RangeError(`Invalid locale: ${tag}`);
    return canonical;
}

function requireUiLocale(tag: string): string {
    const base = localeBase(tag);
    if (!base) throw new RangeError(`Invalid locale: ${tag}`);
    return requireLocale(base);
}

/** Creates an independent locale store. Persisted and browser preferences are opt-in. */
export function createLocale(options: LocaleOptions = {}): FormattableLanguageStore {
    const defaultLocale = requireUiLocale(options.defaultLocale ?? options.catalogue?.fallbackLocale ?? 'en');
    const supported = Object.freeze([...new Set((options.supported ?? options.catalogue?.locales ?? [defaultLocale]).map(requireUiLocale))]);
    const fallbackLocale = requireUiLocale(options.fallbackLocale ?? options.catalogue?.fallbackLocale ?? defaultLocale);
    if (!supported.includes(defaultLocale) || !supported.includes(fallbackLocale)) {
        throw new RangeError('Default and fallback locales must be supported.');
    }
    const match = createLocaleMatcher(supported, options.aliases);
    const preferences = localePreferences(options, match, supported, defaultLocale);
    const resolvedFormat = resolveFormatLocale(options, preferences.hydrated);
    const formats = formatPreference(options);
    let formatOverride = (formats.saved ? canonicalLocale(formats.saved) : undefined) ?? resolvedFormat;
    const snapshotFor = (locale: string, translator: CatalogTranslator | undefined, format: string | undefined): LocaleSnapshot => Object.freeze({
        locale, supported, formatLocale: format ?? locale,
        ...(translator && { t: translator.t.bind(translator) }),
        ...(translator?.tWithLocale && { tWithLocale: translator.tWithLocale.bind(translator) }),
    });
    let serverSnapshot = snapshotFor(preferences.server, undefined, resolvedFormat);
    let snapshot = preferences.initial === preferences.server && formatOverride === resolvedFormat ? serverSnapshot : snapshotFor(preferences.initial, undefined, formatOverride);
    let requestId = 0;
    const listeners = new Set<() => void>();

    let unsubscribePreferences: (() => void) | undefined;

    function commit(next: LocaleSnapshot, persist: boolean): void {
        const saveSelection = persist && snapshot.locale !== next.locale;
        snapshot = next;
        if (saveSelection) preferences.persist(next.locale);
        listeners.forEach(listener => listener());
        if (saveSelection) notifyChange(next.locale);
    }

    function notifyChange(tag: string): void {
        try {
            options.onChange?.(tag);
        } catch {
            console.error('The locale onChange callback failed.');
        }
    }

    function isReady(canonical: string): boolean {
        return canonical === snapshot.locale && (!options.catalogRegistry || snapshot.t !== undefined);
    }

    async function loadTranslator(tag: string): Promise<{ translator?: CatalogTranslator } | undefined> {
        try {
            return { translator: await options.catalogRegistry?.load(tag) };
        } catch {
            return undefined;
        }
    }

    function adoptServerSnapshot(next: LocaleSnapshot, translator: CatalogTranslator | undefined, initial: boolean): void {
        if (!initial || serverSnapshot.locale !== next.locale) return;
        serverSnapshot = formatOverride === resolvedFormat ? next : snapshotFor(next.locale, translator, resolvedFormat);
    }

    async function update(tag: string, persist: boolean, initial = false): Promise<boolean> {
        const canonical = match(tag);
        if (!canonical) return false;
        const id = ++requestId;
        if (isReady(canonical)) return true;
        const loaded = options.catalogRegistry ? await loadTranslator(canonical) : {};
        if (!loaded || id !== requestId) return false;
        const next = snapshotFor(canonical, loaded.translator, formatOverride);
        adoptServerSnapshot(next, loaded.translator, initial);
        commit(next, persist);
        return true;
    }

    function needsHydrationSnapshot(): boolean {
        return !!options.catalogRegistry && !!preferences.hydrated && preferences.server !== preferences.initial;
    }

    async function prepareHydration(): Promise<boolean> {
        if (!needsHydrationSnapshot()) return true;
        const loaded = await loadTranslator(preferences.server);
        if (!loaded) return false;
        serverSnapshot = snapshotFor(preferences.server, loaded.translator, resolvedFormat);
        return true;
    }

    function setFormatLocale(tag?: string): void {
        const next = tag === undefined ? undefined : canonicalLocale(tag);
        if (tag !== undefined && !next) {
            warnInvalidFormatLocale(tag);
            return;
        }
        if (next === formatOverride) return;
        formatOverride = next;
        formats.persist(next);
        snapshot = Object.freeze({ ...snapshot, formatLocale: next ?? snapshot.locale });
        listeners.forEach(listener => listener());
    }

    const selection = update(preferences.initial, false, true);
    const ready = Promise.all([selection, prepareHydration()]).then(results => results.every(Boolean));

    return {
        ...(options.request && { requestScoped: true }),
        getSnapshot: () => snapshot,
        getServerSnapshot: () => serverSnapshot,
        subscribe: listener => {
            const subscription = () => listener();
            if (listeners.size === 0) unsubscribePreferences = preferences.subscribe(tag => { void update(tag, false); });
            listeners.add(subscription);
            return () => {
                listeners.delete(subscription);
                if (listeners.size === 0) unsubscribePreferences?.();
            };
        },
        setLocale: tag => {
            if (!match(tag)) warnUnsupportedLocale(tag, supported);
            void update(tag, true);
        },
        setFormatLocale,
        setLanguage: tag => update(tag, true),
        t: (id, values) => snapshot.t?.(id, values),
        ready,
    };
}

function resolveFormatLocale(options: LocaleOptions, hydrated?: string): string | undefined {
    if (options.formatLocale !== undefined) return requireLocale(options.formatLocale);
    if (!hydrated || !options.hydration?.formatLocale) return undefined;
    const format = canonicalLocale(options.hydration.formatLocale);
    return format === hydrated ? undefined : format;
}
