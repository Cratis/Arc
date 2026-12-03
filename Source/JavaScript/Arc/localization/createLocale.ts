// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { canonicalLocale, localeBase } from './localeBase.js';
import { createLocaleMatcher } from './localeTag.js';

/** The UI language and independent regional formatting preference. */
export interface LocaleSnapshot {
    readonly locale: string;
    readonly supported: readonly string[];
    readonly formatLocale: string;
}

export interface LocaleStore {
    getSnapshot(): LocaleSnapshot;
    getServerSnapshot(): LocaleSnapshot;
    subscribe(listener: () => void): () => void;
    setLocale(tag: string): void;
}

export interface LocaleOptions {
    readonly supported?: readonly string[];
    readonly defaultLocale?: string;
    readonly fallbackLocale?: string;
    readonly catalogue?: { readonly locales: readonly string[]; readonly fallbackLocale: string };
    readonly storageKey?: string;
    readonly formatLocale?: string;
    readonly detectBrowserLanguage?: boolean;
    readonly aliases?: Readonly<Record<string, string>>;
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
export function createLocale(options: LocaleOptions = {}): LocaleStore {
    const defaultLocale = requireUiLocale(options.defaultLocale ?? options.catalogue?.fallbackLocale ?? 'en');
    const supported = Object.freeze([...new Set((options.supported ?? options.catalogue?.locales ?? [defaultLocale]).map(requireUiLocale))]);
    const fallbackLocale = requireUiLocale(options.fallbackLocale ?? options.catalogue?.fallbackLocale ?? defaultLocale);
    if (!supported.includes(defaultLocale) || !supported.includes(fallbackLocale)) {
        throw new RangeError('Default and fallback locales must be supported.');
    }
    const match = createLocaleMatcher(supported, options.aliases);
    const formatLocale = options.formatLocale === undefined ? undefined : requireLocale(options.formatLocale);
    const snapshotFor = (locale: string): LocaleSnapshot => Object.freeze({ locale, supported, formatLocale: formatLocale ?? locale });
    const serverSnapshot = snapshotFor(defaultLocale);
    const browser = typeof window === 'undefined' ? undefined : window;
    const key = options.storageKey;
    let storage: Storage | undefined;
    let saved: string | undefined;
    try {
        storage = key === undefined ? undefined : browser?.localStorage;
        const value = key === undefined ? undefined : storage?.getItem(key);
        saved = value ? match(value) : undefined;
    } catch {
        // Storage may be disabled or unavailable in this context.
    }
    const browserMatch = options.detectBrowserLanguage
        ? browser?.navigator?.languages?.map(match).find(tag => tag !== undefined)
        : undefined;
    const initialLocale = saved ?? browserMatch ?? defaultLocale;
    let snapshot = initialLocale === defaultLocale ? serverSnapshot : snapshotFor(initialLocale);
    const listeners = new Set<() => void>();

    function update(tag: string, persist: boolean): void {
        const canonical = match(tag);
        if (!canonical) return;
        if (canonical === snapshot.locale) return;
        snapshot = snapshotFor(canonical);
        if (persist && key !== undefined) {
            try {
                storage?.setItem(key, canonical);
            } catch {
                // Keep the in-memory selection when writing is denied.
            }
        }
        listeners.forEach(listener => listener());
    }

    function onStorage(event: StorageEvent): void {
        if (event.storageArea !== storage) return;
        if (event.key === key || event.key === null) update(event.newValue ?? browserMatch ?? defaultLocale, false);
    }

    return {
        getSnapshot: () => snapshot,
        getServerSnapshot: () => serverSnapshot,
        subscribe: listener => {
            const subscription = () => listener();
            if (listeners.size === 0 && storage) browser?.addEventListener('storage', onStorage);
            listeners.add(subscription);
            return () => {
                listeners.delete(subscription);
                if (listeners.size === 0 && storage) browser?.removeEventListener('storage', onStorage);
            };
        },
        setLocale: tag => update(tag, true),
    };
}
