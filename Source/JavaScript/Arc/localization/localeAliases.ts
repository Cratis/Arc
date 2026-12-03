// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { localeBase } from './localeBase.js';

type RewriteTag = (tag: string) => string | undefined;

function readAliases(entries: Readonly<Record<string, string>>): Map<string, string> {
    const aliases = new Map<string, string>();
    for (const [from, to] of Object.entries(entries)) {
        const key = from.toLowerCase();
        if (localeBase(from) !== from || localeBase(to) !== to || aliases.has(key)) {
            throw new RangeError('Locale aliases must contain distinct base tags.');
        }
        aliases.set(key, to.toLowerCase());
    }
    return aliases;
}

function primary(tag: string): string {
    const separator = tag.indexOf('-');
    return separator < 0 ? tag : tag.slice(0, separator);
}

function checkForCycles(start: string, next: RewriteTag): void {
    const seen = new Set<string>();
    for (let tag: string | undefined = start; tag !== undefined; tag = next(tag)) {
        if (seen.has(tag)) throw new RangeError('Locale aliases cannot contain cycles.');
        seen.add(tag);
    }
}

export function createAliasResolver(entries: Readonly<Record<string, string>>): (tag: string) => string {
    const aliases = readAliases(entries);

    function rewrite(tag: string): string | undefined {
        const exact = aliases.get(tag);
        if (exact !== undefined) return exact;
        const from = primary(tag);
        const to = aliases.get(from);
        return to === undefined ? undefined : to + tag.slice(from.length);
    }

    function rewritePrimary(tag: string): string | undefined {
        const to = aliases.get(tag);
        return to === undefined ? undefined : primary(to);
    }

    // A retained suffix can bypass every whole-tag alias, so check the language-only graph first.
    for (const tag of aliases.keys()) {
        if (primary(tag) === tag) checkForCycles(tag, rewritePrimary);
    }
    for (const tag of aliases.keys()) checkForCycles(tag, rewrite);

    return tag => {
        let target = rewrite(tag);
        while (target !== undefined) {
            tag = target;
            target = rewrite(tag);
        }
        return tag;
    };
}
