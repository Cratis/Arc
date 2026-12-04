// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { createLocaleMatcher } from './localeTag.js';
import { replyLanguage } from './requestLocale.js';

const developmentBuild = (import.meta as ImportMeta & { readonly env?: { readonly DEV?: boolean } }).env?.DEV === true;
let developmentOverride: boolean | undefined;
const reported = new Set<string>();

/**
 * Whether localization development diagnostics should be emitted.
 * @returns True for development builds unless a spec override is active.
 */
export function isLocalizationDevelopment(): boolean {
    return developmentOverride ?? developmentBuild;
}

/**
 * Overrides localization development diagnostics for a spec and forgets what was already reported.
 * @param value True or false to override the build environment; undefined to restore it.
 */
export function setLocalizationDiagnosticsForTesting(value: boolean | undefined): void {
    developmentOverride = value;
    reported.clear();
}

/**
 * Warns in development that `setLocale` ignored a tag the store does not support.
 * @param tag The requested tag.
 * @param supported The supported UI languages.
 */
export function warnUnsupportedLocale(tag: string, supported: readonly string[]): void {
    if (!isLocalizationDevelopment()) return;
    console.warn(`Arc localization: setLocale('${tag}') was ignored because it is not one of the supported languages (${supported.join(', ')}).`);
}

/**
 * Warns in development that `setFormatLocale` ignored an invalid tag.
 * @param tag The requested tag.
 */
export function warnInvalidFormatLocale(tag: string): void {
    if (!isLocalizationDevelopment()) return;
    console.warn(`Arc localization: setFormatLocale('${tag}') was ignored because it is not a valid locale tag.`);
}

/**
 * Warns once per language pair in development when the server answered in another language than the request asked for.
 * Requests that sent a preference list have no single requested tag and are skipped.
 * @param requestHeaders The headers the request was sent with.
 * @param response The response, whose `Content-Language` is compared.
 */
export function reportReplyLanguage(requestHeaders: HeadersInit | undefined, response: { headers?: Headers } | undefined): void {
    if (!isLocalizationDevelopment()) return;
    try {
        const requested = new Headers(requestHeaders).get('Accept-Language')?.trim();
        if (!requested || /[,;*]/.test(requested)) return;
        const received = replyLanguage(response?.headers?.get('Content-Language'));
        if (!received || createLocaleMatcher([received])(requested) !== undefined) return;
        const key = `${requested.toLowerCase()}|${received.toLowerCase()}`;
        if (reported.has(key)) return;
        reported.add(key);
        console.warn(`Arc localization: requested UI language '${requested}' but the server replied in '${received}'. Align the client's supported languages with the server's SupportedUICultures/DefaultUICulture.`);
    } catch {
        // Diagnostics must never affect a request.
    }
}
