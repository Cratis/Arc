// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

export function canonicalLocale(tag: string): string | undefined {
    try {
        return Intl.getCanonicalLocales(tag)[0];
    } catch {
        return undefined;
    }
}

export function matchLocale(tag: string, available: readonly string[]): string | undefined {
    const canonical = canonicalLocale(tag);
    if (!canonical || available.includes(canonical)) return canonical;

    let parent = new Intl.Locale(canonical).baseName;
    while (parent) {
        if (available.includes(parent)) return parent;
        const separator = parent.lastIndexOf('-');
        if (separator < 0) break;
        parent = parent.slice(0, separator);
    }
    return undefined;
}
