// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createAliasResolver } from './localeAliases.js';

import { localeBase } from './localeBase.js';

export { canonicalLocale } from './localeBase.js';

export function createLocaleMatcher(
    available: readonly string[],
    aliases: Readonly<Record<string, string>> = {}
): (tag: string) => string | undefined {
    const supported = new Map(available.map(tag => [tag.toLowerCase(), tag]));
    const resolveAliases = createAliasResolver(aliases);
    return tag => {
        const candidate = localeBase(tag)?.toLowerCase();
        if (!candidate) return undefined;
        const exact = supported.get(candidate);
        if (exact !== undefined) return exact;

        const aliased = resolveAliases(candidate);
        let parent = aliased;
        while (parent) {
            const match = supported.get(parent);
            if (match !== undefined) return match;
            const separator = parent.lastIndexOf('-');
            if (separator < 0) break;
            parent = parent.slice(0, separator);
        }

        let descendant: string | undefined;
        for (const [base, spelling] of supported) {
            if (!base.startsWith(`${aliased}-`)) continue;
            if (descendant !== undefined) return undefined;
            descendant = spelling;
        }
        return descendant;
    };
}
