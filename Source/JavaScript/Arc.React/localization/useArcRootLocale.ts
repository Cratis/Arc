// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useEffect, useInsertionEffect, useMemo, useSyncExternalStore } from 'react';
import { createLocale, localeDirection, type LocaleOptions, type LocaleSnapshot, type LocaleStore } from '@cratis/arc/localization';
import type { QueryInstanceCache } from '@cratis/arc/queries';
import type { ArcLocale } from '../ArcContext.js';
import { invalidateLocaleQueries } from '../queries/ReconnectableQueryCache.js';

const noSnapshot = () => undefined;
const disabledLocale = {
    getSnapshot: noSnapshot,
    getServerSnapshot: noSnapshot,
    subscribe: () => () => undefined,
    invalidate: () => undefined,
};

function bindLocale(store: LocaleStore, cache: QueryInstanceCache) {
    const views = new WeakMap<LocaleSnapshot, ArcLocale>();
    function view(snapshot: LocaleSnapshot): ArcLocale {
        const existing = views.get(snapshot);
        if (existing) return existing;
        const locale = Object.freeze({
            ...snapshot,
            setLocale: (tag: string) => store.setLocale(tag),
            setLanguage: store.setLanguage?.bind(store),
            setFormatLocale: store.setFormatLocale?.bind(store),
        });
        views.set(snapshot, locale);
        return locale;
    }
    return {
        getSnapshot: () => view(store.getSnapshot()),
        getServerSnapshot: () => view(store.getServerSnapshot()),
        subscribe: (onChange: () => void) => {
            let previous = store.getSnapshot();
            return store.subscribe(() => {
                const next = store.getSnapshot();
                if (previous === next) return;
                const oldView = views.get(previous);
                previous = next;
                if (oldView) invalidateLocaleQueries(oldView, cache);
                onChange();
            });
        },
        invalidate: () => {
            const current = views.get(store.getSnapshot());
            if (current) invalidateLocaleQueries(current, cache);
        },
    };
}

/** Subscribes Arc to its own locale without changing global transport configuration. */
export function useArcRootLocale(input: LocaleStore | LocaleOptions | undefined, cache: QueryInstanceCache) {
    const store = useMemo(() => input && ('getSnapshot' in input ? input : createLocale(input)), [input]);
    const binding = useMemo(() => store ? bindLocale(store, cache) : disabledLocale, [store, cache]);
    const locale = useSyncExternalStore<ArcLocale | undefined>(binding.subscribe, binding.getSnapshot, binding.getServerSnapshot);
    useInsertionEffect(() => () => binding.invalidate(), [binding]);

    useDocumentLanguage(locale?.locale);
    return { locale, store };
}

function useDocumentLanguage(language?: string): void {
    useEffect(() => {
        if (!language || typeof document === 'undefined') return;
        const root = document.documentElement;
        const previous = root.getAttribute('lang');
        const previousDirection = root.getAttribute('dir');
        const direction = localeDirection(language);
        root.lang = language;
        root.dir = direction;
        return () => {
            if (root.lang === language) {
                if (previous === null) root.removeAttribute('lang');
                else root.lang = previous;
            }
            if (root.dir === direction) {
                if (previousDirection === null) root.removeAttribute('dir');
                else root.dir = previousDirection;
            }
        };
    }, [language]);
}
