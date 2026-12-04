// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { LocaleOptions } from './createLocale.js';
import { matchAcceptLanguage, readCultureCookie, writeCultureCookie } from './requestLocale.js';

type MatchLocale = (tag: string) => string | undefined;

export function localePreferences(options: LocaleOptions, match: MatchLocale, supported: readonly string[], fallback: string) {
    const browser = options.request || typeof window === 'undefined' ? undefined : window;
    const guest = browser && browserPreferences(browser, options);
    const app = matchPreference(options.initialLocale, match);
    const hydrated = matchPreference(options.hydration?.locale, match);
    const cookie = matchPreference(cultureCookie(options, browser), match);
    const browserOrDefault = () => {
        if (hydrated) return hydrated;
        const header = options.request?.acceptLanguage;
        if (header !== undefined) return matchAcceptLanguage(header, supported, fallback, options.aliases);
        return detectBrowserLanguage(options, browser, match) ?? fallback;
    };
    const saved = matchPreference(guest?.saved, match);
    const initial = app ?? cookie ?? saved ?? hydrated ?? browserOrDefault();

    return {
        initial,
        server: hydrated ?? (browser && !app ? fallback : initial),
        hydrated,
        persist: (tag: string) => guest?.persist(tag),
        subscribe(onChange: (tag: string) => void) {
            if (app) return undefined;
            return guest?.subscribe(tag => onChange(tag ?? browserOrDefault()));
        },
    };
}

/** Remembers the regional format in local storage under `formatStorageKey`, in a browser only. */
export function formatPreference({ formatStorageKey, request }: LocaleOptions) {
    const browser = request || typeof window === 'undefined' || formatStorageKey === undefined ? undefined : window;
    const storage = browser && tryPreference(() => browser.localStorage);
    return {
        saved: formatStorageKey === undefined ? undefined : tryPreference(() => storage?.getItem(formatStorageKey)) ?? undefined,
        persist(tag: string | undefined) {
            if (formatStorageKey === undefined) return;
            tryPreference(() => tag === undefined ? storage?.removeItem(formatStorageKey) : storage?.setItem(formatStorageKey, tag));
        },
    };
}

function matchPreference(tag: string | null | undefined, match: MatchLocale): string | undefined {
    return tag ? match(tag) : undefined;
}

function cultureCookie(options: LocaleOptions, browser: Window | undefined): string | undefined {
    if (!options.cookie) return undefined;
    return tryPreference(() => readCultureCookie(options.request?.cookieHeader ?? browser?.document?.cookie));
}

function detectBrowserLanguage(options: LocaleOptions, browser: Window | undefined, match: MatchLocale): string | undefined {
    if (!options.detectBrowserLanguage) return undefined;
    return browser?.navigator?.languages?.map(match).find(tag => tag !== undefined);
}

function browserPreferences(browser: Window, { storageKey, cookie }: LocaleOptions) {
    const storage = storageKey === undefined ? undefined : tryPreference(() => browser.localStorage);
    const saved = storageKey === undefined ? undefined : tryPreference(() => storage?.getItem(storageKey));
    return {
        saved,
        persist(tag: string) {
            if (storageKey !== undefined) tryPreference(() => storage?.setItem(storageKey, tag));
            if (cookie && browser.document) tryPreference(() => writeCultureCookie(browser.document, tag));
        },
        subscribe(onChange: (tag: string | null) => void) {
            if (!storage) return undefined;
            const onStorage = (event: StorageEvent) => {
                if (event.storageArea !== storage) return;
                if (event.key === storageKey || event.key === null) onChange(event.newValue);
            };
            browser.addEventListener('storage', onStorage);
            return () => browser.removeEventListener('storage', onStorage);
        },
    };
}

function tryPreference<T>(action: () => T): T | undefined {
    try {
        return action();
    } catch {
        // Storage and cookie access can be denied by the browser.
        return undefined;
    }
}
