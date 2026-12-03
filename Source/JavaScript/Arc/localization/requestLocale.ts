// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createAliasResolver } from './localeAliases.js';
import { canonicalLocale, localeBase } from './localeBase.js';
import { createLocaleMatcher } from './localeTag.js';

/** The raw localization headers for one server-rendered request. */
export interface LocaleRequest {
    readonly cookieHeader?: string;
    readonly acceptLanguage?: string;
}

const cultureCookie = '.AspNetCore.Culture';

/** A single reply tag, or the highest-priority concrete language sent by this request. */
export function replyLanguage(contentLanguage?: string | null, acceptLanguage?: string): string | undefined {
    const reply = contentLanguage?.trim();
    if (reply && localeBase(reply)) return canonicalLocale(reply) ?? reply;
    if (!acceptLanguage) return undefined;
    const requested = readPreferences(acceptLanguage, {}).find(preference => preference.quality > 0 && preference.tag !== '*')?.tag;
    return requested && (canonicalLocale(requested) ?? requested);
}

export function readCultureCookie(header = ''): string | undefined {
    const values = header.split(/[;,]/).flatMap(part => {
        const separator = part.indexOf('=');
        const name = (separator === -1 ? part : part.slice(0, separator)).trim();
        return name.toLowerCase() === cultureCookie.toLowerCase() ? [part.slice(separator + 1).trim()] : [];
    });
    if (values.length !== 1) return undefined;
    try {
        const value = decodeURIComponent(values[0].replace(/^"(.*)"$/, '$1'));
        const fields = /^c=([^|=]*)\|uic=([^|=]*)$/.exec(value);
        return fields && (fields[2] || fields[1]) || undefined;
    } catch {
        return undefined;
    }
}

export function writeCultureCookie(document: Document, tag: string): void {
    const value = encodeURIComponent(`c=${tag}|uic=${tag}`);
    const secure = document.location?.protocol === 'https:' ? '; Secure' : '';
    document.cookie = `${cultureCookie}=${value}; Path=/; SameSite=Lax; Max-Age=31536000${secure}`;
}

interface Preference {
    readonly tag: string;
    readonly alias: string;
    readonly quality: number;
    readonly index: number;
}

function readPreferences(header: string, aliases: Readonly<Record<string, string>>): Preference[] {
    if (header.length > 8192 || new TextEncoder().encode(header).length > 8192) return [];
    const resolveAlias = createAliasResolver(aliases);
    const preferences = new Map<string, Preference>();
    header.split(',', 32).forEach((entry, index) => {
        const preference = parsePreference(entry, index, resolveAlias);
        if (!preference) return;
        const { tag, quality } = preference;
        if (quality > (preferences.get(tag)?.quality ?? -1)) preferences.set(tag, preference);
    });
    return [...preferences.values()].sort((left, right) => right.quality - left.quality || left.index - right.index);
}

function parsePreference(entry: string, index: number, resolveAlias: (tag: string) => string): Preference | undefined {
    const fields = /^[\t ]*([^;]*?)[\t ]*(?:;[\t ]*[qQ]=(0(?:\.[0-9]{0,3})?|1(?:\.0{0,3})?)[\t ]*)?$/.exec(entry);
    if (!fields || /[\r\n]/.test(entry)) return undefined;
    const [range, weight = '1'] = fields.slice(1);
    const tag = range === '*' ? range : localeBase(range)?.toLowerCase();
    if (!tag) return undefined;
    return { tag, alias: tag === '*' ? tag : resolveAlias(tag), quality: Number(weight), index };
}

function specificity(range: string, tag: string): number {
    if (range === '*') return 0;
    return tag === range || tag.startsWith(`${range}-`) ? range.length : -1;
}

function isEligible(tag: string, preferences: readonly Preference[]): boolean {
    const lowerTag = tag.toLowerCase();
    let positive = -1;
    let excluded = -1;
    for (const preference of preferences) {
        const written = specificity(preference.tag, lowerTag);
        const aliased = specificity(preference.alias, lowerTag);
        const rank = written >= aliased ? written * 2 + 1 : aliased * 2;
        if (preference.quality === 0) excluded = Math.max(excluded, rank);
        else positive = Math.max(positive, rank);
    }
    return excluded < 0 || positive > excluded;
}

export function matchAcceptLanguage(header: string, supported: readonly string[], defaultLocale: string, aliases = {}): string {
    const preferences = readPreferences(header, aliases);
    const eligible = supported.filter(tag => isEligible(tag, preferences));
    const fallback = eligible.includes(defaultLocale) ? defaultLocale : eligible[0] ?? defaultLocale;
    const match = createLocaleMatcher(eligible, aliases);
    for (const { tag, quality } of preferences) {
        if (quality === 0) break;
        if (tag === '*') return fallback;
        const selected = match(tag);
        if (selected) return selected;
    }
    return fallback;
}
