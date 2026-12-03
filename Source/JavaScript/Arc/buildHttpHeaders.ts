// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from './Globals.js';
import type { GetHttpHeaders } from './GetHttpHeaders.js';
import type { RequestDefaults } from './RequestDefaults.js';

function mergeHeaders(result: Map<string, [string, string]>, headers: HeadersInit | undefined): void {
    if (!headers) return;
    const entries = Symbol.iterator in headers ? headers as Headers | [string, string][] : Object.entries(headers);
    for (const [name, value] of entries) result.set(name.toLowerCase(), [name, value]);
}

/** Commands, polling, and SSE control requests use global headers when not scoped to a client. */
export const globalTransportDefaults: RequestDefaults = {
    get locale() { return Globals.locale; },
    get httpHeadersCallback() { return Globals.httpHeadersCallback; },
};

/** Builds fresh request headers, applying the transport's reserved headers last. */
export function buildHttpHeaders(
    defaults?: RequestDefaults,
    overrides?: GetHttpHeaders,
    reserved?: Record<string, string>,
): Record<string, string> {
    const result = new Map<string, [string, string]>();
    const locale = (defaults ?? Globals).locale?.getSnapshot().locale;
    if (locale) mergeHeaders(result, { 'Accept-Language': locale });
    mergeHeaders(result, defaults?.httpHeadersCallback?.());
    mergeHeaders(result, overrides?.());
    mergeHeaders(result, reserved);
    return Object.fromEntries(result.values());
}

export function jsonRequestHeaders(microservice: string): Record<string, string> {
    const headers: Record<string, string> = { Accept: 'application/json', 'Content-Type': 'application/json' };
    if (microservice) headers[Globals.microserviceHttpHeader] = microservice;
    return headers;
}
