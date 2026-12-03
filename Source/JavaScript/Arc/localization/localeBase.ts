// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

export function canonicalLocale(tag: string): string | undefined {
    try {
        return Intl.getCanonicalLocales(tag)[0];
    } catch {
        return undefined;
    }
}

const concreteTag = /^((?:[a-z]{2,3}(?:-[a-z]{3}){0,3}|[a-z]{4,8})(?:-[a-z]{4})?(?:-(?:[a-z]{2}|[0-9]{3}))?((?:-(?:[a-z0-9]{5,8}|[0-9][a-z0-9]{3}))*))((?:-[a-wy-z0-9](?:-[a-z0-9]{2,8})+)*)(?:-x(?:-[a-z0-9]{1,8})+)?$/i;

export function localeBase(tag: string): string | undefined {
    if (tag.length > 35 || tag.split('-').length > 8) return undefined;
    // Match the written tag, not Intl's implicit aliases.
    const match = concreteTag.exec(tag);
    if (!match || match[0] !== tag) return undefined;
    const [, base, variants, extensions] = match;
    const variantSubtags = variants.toLowerCase().split('-');
    const extensionSingletons = extensions.toLowerCase().split('-').filter(subtag => subtag.length === 1);
    if (new Set(variantSubtags).size !== variantSubtags.length || new Set(extensionSingletons).size !== extensionSingletons.length) return undefined;
    return base;
}
