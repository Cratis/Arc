// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { localeBase } from '../localeBase.js';
import { createLocaleMatcher } from '../localeTag.js';
import { appSettingsChildren, readAppSettingsSection } from './appSettings.js';
import type { Report } from './packs.js';
import { collectValidation, readPolicyAliases, ValidationError, type LocalizationProject } from './project.js';

const section = 'Cratis:Arc:Localization';

// The server only starts with canonical culture names (LocalizationOptionsValidator), so casing must match exactly:
// lowercase language and extended language, titlecase script, uppercase region. Variant casing follows the runtime's
// culture list (en-US-POSIX, ca-ES-valencia), which this check cannot see, so variants are left as written.
function hasCanonicalSubtag(subtag: string, index: number): boolean {
    if (index === 0 || /^[a-z]{3}$/i.test(subtag)) return subtag === subtag.toLowerCase();
    if (/^[a-z]{4}$/i.test(subtag)) return subtag === subtag[0].toUpperCase() + subtag.slice(1).toLowerCase();
    if (/^(?:[a-z]{2}|[0-9]{3})$/i.test(subtag)) return subtag === subtag.toUpperCase();
    return true;
}

function isCanonicalBaseTag(value: unknown): value is string {
    return typeof value === 'string' && localeBase(value) === value && value.split('-').every(hasCanonicalSubtag);
}

function containsDistinctLanguages(value: unknown[]): value is string[] {
    return value.length > 0 && value.every(isCanonicalBaseTag) && new Set(value.map(tag => tag.toLowerCase())).size === value.length;
}

function readServerPolicy(file: string, label: string) {
    const settings = readAppSettingsSection(file, section);
    const languages = appSettingsChildren(settings, 'supporteduicultures').map(([, value]) => value);
    if (!containsDistinctLanguages(languages)) throw new ValidationError(`${label}: SupportedUICultures must contain distinct canonical base tags and cannot be empty.`);
    const defaultLocale = settings.get('defaultuiculture');
    if (typeof defaultLocale !== 'string' || !languages.includes(defaultLocale)) {
        throw new ValidationError(`${label}: DefaultUICulture must be a member of SupportedUICultures.`);
    }
    const aliasEntries = appSettingsChildren(settings, 'aliases');
    const aliases = aliasEntries.length ? Object.fromEntries(aliasEntries) : settings.get('aliases');
    return { languages, defaultLocale, aliases: readPolicyAliases(aliases, label) };
}

export function checkServerPolicy(project: LocalizationProject, file: string, error: Report): void {
    const label = `${file} (${section})`;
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
    checkAliases({ aliases: project.aliases, match: matchClient }, { aliases: server.aliases, match: matchServer }, report);
}

type Match = ReturnType<typeof createLocaleMatcher>;

interface AliasPolicy {
    readonly aliases: Readonly<Record<string, string>>;
    readonly match: Match;
}

function checkAliases(client: AliasPolicy, server: AliasPolicy, error: Report): void {
    const remaining = new Map(Object.entries(server.aliases).map(([source, target]) => [source.toLowerCase(), target]));
    for (const [source, target] of Object.entries(client.aliases)) {
        const key = source.toLowerCase();
        const difference = compareAliasTargets(server.match, target, remaining.get(key));
        if (difference) error(`alias ${source} ${difference}`);
        remaining.delete(key);
    }
    for (const [source] of [...remaining].filter(([, target]) => client.match(target) !== undefined)) {
        error(`alias ${source} is missing from localization.json.`);
    }
}

function compareAliasTargets(match: Match, client: string, server: string | undefined): string | undefined {
    if (server === undefined) return 'is missing from server settings.';
    const serverMatch = match(server);
    return serverMatch === undefined || match(client) !== serverMatch ? 'does not match the frontend alias.' : undefined;
}
