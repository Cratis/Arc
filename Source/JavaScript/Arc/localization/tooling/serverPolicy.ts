// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { localeBase } from '../localeBase.js';
import { createLocaleMatcher } from '../localeTag.js';
import type { Report } from './packs.js';
import { collectValidation, isRecord, readJson, readPolicyAliases, ValidationError, type LocalizationProject } from './project.js';

function setting(section: unknown, key: string): unknown {
    if (!isRecord(section)) return undefined;
    return Object.entries(section).find(([name]) => name.toLowerCase() === key)?.[1];
}

function isBaseTag(value: unknown): value is string {
    return typeof value === 'string' && localeBase(value) === value;
}

function containsDistinctLanguages(value: unknown): value is string[] {
    return Array.isArray(value) && value.length > 0 && value.every(isBaseTag) &&
        new Set(value.map(tag => tag.toLowerCase())).size === value.length;
}

function readServerPolicy(file: string, label: string) {
    const localization = setting(setting(setting(readJson(file), 'cratis'), 'arc'), 'localization');
    const languages = setting(localization, 'supporteduicultures');
    if (!containsDistinctLanguages(languages)) throw new ValidationError(`${label}: SupportedUICultures must contain distinct base tags and cannot be empty.`);
    const fallback = setting(localization, 'defaultuiculture');
    const defaultLocale = typeof fallback === 'string' ? languages.find(tag => tag.toLowerCase() === fallback.toLowerCase()) : undefined;
    if (defaultLocale === undefined) throw new ValidationError(`${label}: DefaultUICulture must be a member of SupportedUICultures.`);
    return { languages, defaultLocale, aliases: readPolicyAliases(setting(localization, 'aliases'), label) };
}

export function checkServerPolicy(project: LocalizationProject, file: string, error: Report): void {
    const label = `${file} (Cratis:Arc:Localization)`;
    const server = collectValidation(() => readServerPolicy(file, label), error);
    if (!server) return;
    const matchServer = createLocaleMatcher(server.languages, server.aliases);
    const matchClient = createLocaleMatcher(project.languages, project.aliases);
    const report = (message: string) => error(`${label}: ${message}`);
    for (const tag of project.languages.filter(tag => matchServer(tag) === undefined)) {
        report(`${tag} has no unambiguous match in SupportedUICultures.`);
    }
    if (matchServer(project.defaultLocale) !== server.defaultLocale || matchClient(server.defaultLocale) !== project.defaultLocale) {
        report(`frontend default ${project.defaultLocale} and DefaultUICulture ${server.defaultLocale} must resolve to each other.`);
    }
    checkAliases(project.aliases, server.aliases, matchServer, report);
}

type Aliases = Readonly<Record<string, string>>;
type Match = ReturnType<typeof createLocaleMatcher>;

function checkAliases(client: Aliases, server: Aliases, matchServer: Match, error: Report): void {
    const remaining = new Map(Object.entries(server).map(([source, target]) => [source.toLowerCase(), target]));
    for (const [source, target] of Object.entries(client)) {
        const key = source.toLowerCase();
        const serverTarget = remaining.get(key);
        const serverMatch = serverTarget === undefined ? undefined : matchServer(serverTarget);
        if (serverMatch === undefined || matchServer(target) !== serverMatch) {
            error(`alias ${source} does not match the frontend alias.`);
        }
        remaining.delete(key);
    }
    for (const source of remaining.keys()) error(`alias ${source} is missing from localization.json.`);
}
