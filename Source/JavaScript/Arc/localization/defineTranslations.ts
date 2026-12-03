// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { canonicalLocale, localeBase } from './localeBase.js';
import { createLocaleMatcher } from './localeTag.js';

type TranslationValue = string | readonly TranslationValue[] | { readonly [key: string]: TranslationValue };
type TranslationTree = { readonly [key: string]: TranslationValue };

type Widen<T> = T extends string ? string
    : T extends readonly (infer Item)[] ? readonly Widen<Item>[]
    : { readonly [Key in keyof T]: Widen<T[Key]> };

type SameKeys<Shape, Candidate> = Candidate extends Shape
    ? Shape extends string ? Candidate
        : Candidate extends readonly (infer Item)[]
            ? Shape extends readonly (infer Expected)[] ? readonly SameKeys<Expected, Item>[] : never
            : { [Key in keyof Candidate]: Key extends keyof Shape ? SameKeys<Shape[Key], Candidate[Key]> : never }
    : never;

export interface TranslationCatalogue<Tree> {
    readonly locales: readonly string[];
    readonly fallbackLocale: string;
    forLocale(tag: string): Tree;
}

/** Defines complete translation packs with the fallback pack as the key contract. */
export function defineTranslations<const Tree extends TranslationTree, const Packs extends Record<string, Widen<Tree>>>(
    fallbackTag: string,
    fallbackTree: Tree,
    otherPacks: Packs & { [Tag in keyof Packs]: SameKeys<Widen<Tree>, Packs[Tag]> },
): TranslationCatalogue<Widen<Tree>> {
    const fallbackLocale = canonicalLocale(localeBase(fallbackTag) ?? '');
    if (!fallbackLocale) throw new RangeError(`Invalid locale: ${fallbackTag}`);
    const fallback = fallbackTree as unknown as Widen<Tree>;
    const packs = new Map([[fallbackLocale, fallback]]);
    for (const [tag, tree] of Object.entries(otherPacks)) {
        const locale = canonicalLocale(localeBase(tag) ?? '');
        if (!locale || packs.has(locale)) throw new RangeError(`Invalid or duplicate translation locale: ${tag}`);
        packs.set(locale, tree);
    }
    const locales = Object.freeze([...packs.keys()]);
    const match = createLocaleMatcher(locales);
    return { locales, fallbackLocale, forLocale: tag => packs.get(match(tag) ?? fallbackLocale) ?? fallback };
}
