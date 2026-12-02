// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { GetHttpHeaders } from '../GetHttpHeaders.js';
import { buildHttpHeaders } from '../buildHttpHeaders.js';
import type { RequestDefaults } from '../RequestDefaults.js';
import { canonicalLocale } from '../localization/localeTag.js';
import { PollingOptions } from './PollingOptions.js';
import { PollingQueryConnection } from './PollingQueryConnection.js';
import { Globals } from '../Globals.js';
import { joinPaths } from '../joinPaths.js';
import { UrlHelpers } from '../UrlHelpers.js';
import { IObservableQueryConnection } from './IObservableQueryConnection.js';
import { ObservableQueryConnection } from './ObservableQueryConnection.js';
import { QueryTransportMethod } from './QueryTransportMethod.js';
import { ServerSentEventQueryConnection, SSE_HUB_ROUTE } from './ServerSentEventQueryConnection.js';
import { ServerSentEventHubConnection } from './ServerSentEventHubConnection.js';
import { WebSocketHubConnection } from './WebSocketHubConnection.js';
import { MultiplexedObservableQueryConnection, WS_HUB_ROUTE, getOrCreateMultiplexer } from './ObservableQueryMultiplexer.js';

/**
 * The SSE subscribe POST endpoint route.
 */
export const SSE_SUBSCRIBE_ROUTE = '/.cratis/queries/sse/subscribe';

/**
 * The SSE unsubscribe POST endpoint route.
 */
export const SSE_UNSUBSCRIBE_ROUTE = '/.cratis/queries/sse/unsubscribe';

/**
 * Describes what the factory needs to know about a query in order to create
 * the right connection. Transport details are intentionally absent — the
 * factory reads those from {@link Globals}.
 */
export interface QueryConnectionDescriptor {
    /** The route template (e.g. `/api/accounts/debit/all-accounts`). */
    route: string;
    /** Fully-qualified backend query name used by hub transports. */
    queryName: string;
    /** Origin base URL (e.g. `http://localhost:5000`). */
    origin: string;
    /** API base path prefix. */
    apiBasePath: string;
    /** Microservice identifier. */
    microservice: string;
    /** Route/query arguments for the current subscription. */
    args?: object;
    /** Per-query custom headers used by polling and SSE control requests. */
    httpHeadersCallback?: GetHttpHeaders;
    /** Optional defaults scoped to this client. */
    requestDefaults?: RequestDefaults;
    /** Per-query timing overrides for HTTP polling. */
    pollingOptions?: Partial<PollingOptions>;
}

/**
 * Single entry-point for creating observable query connections.
 *
 * Polling always uses each query's HTTP route. Persistent transports use a
 * 2x2 matrix of (direct | hub) x (WebSocket | SSE):
 *
 * |                | Direct (per-query URL)         | Hub (centralized endpoint)    |
 * |----------------|-------------------------------|-------------------------------|
 * | **WebSocket**  | ObservableQueryConnection                | MultiplexedObservableQueryConnection |
 * | **SSE**        | ServerSentEventQueryConnection           | MultiplexedObservableQueryConnection |
 *
 * In multiplexed mode, both transports share the same multiplexer — it creates either
 * WebSocket or SSE connections depending on the transport setting.
 *
 * {@link ObservableQueryFor} never needs to know which transport is in use.
 */
export function createObservableQueryConnection<TDataType>(descriptor: QueryConnectionDescriptor): IObservableQueryConnection<TDataType> {
    if (Globals.queryTransportMethod === QueryTransportMethod.Polling) {
        return new PollingQueryConnection<TDataType>(
            buildDirectUrl(descriptor), descriptor.httpHeadersCallback ?? (() => ({})),
            descriptor.microservice, { ...Globals.queryPollingOptions, ...descriptor.pollingOptions }, descriptor.requestDefaults
        );
    }

    const locale = (descriptor.requestDefaults ?? Globals).locale;
    const language = locale && streamLanguage(descriptor);
    const isSSE = Globals.queryTransportMethod === QueryTransportMethod.ServerSentEvents;

    if (Globals.queryDirectMode) {
        return isSSE
            ? new ServerSentEventQueryConnection<TDataType>(withStreamLanguage(buildDirectUrl(descriptor), !!locale, language))
            : new ObservableQueryConnection<TDataType>(withStreamLanguage(buildDirectUrl(descriptor), !!locale, language), descriptor.microservice);
    }

    return createMultiplexedConnection<TDataType>(descriptor, isSSE, language);
}

/**
 * Determines whether the selected transport connects to each query's own route rather than a hub.
 * @returns True for direct mode or HTTP polling.
 */
export function connectsToQueryRoute(): boolean {
    return Globals.queryDirectMode || Globals.queryTransportMethod === QueryTransportMethod.Polling;
}

// ---- Direct mode: one connection per query, hitting the query's own URL ----

function buildDirectUrl(descriptor: QueryConnectionDescriptor): URL {
    const { route } = UrlHelpers.replaceRouteParameters(descriptor.route, descriptor.args as object);
    const actualRoute = joinPaths(descriptor.apiBasePath, route);
    return UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, actualRoute);
}

const streamLocaleParameter = '_cratisUiCulture';

function streamLanguage(descriptor: QueryConnectionDescriptor): string | undefined {
    const headers = buildHttpHeaders(descriptor.requestDefaults, descriptor.httpHeadersCallback);
    const language = Object.entries(headers).find(([name]) => name.toLowerCase() === 'accept-language')?.[1];
    // Native transports cannot carry an Accept-Language preference list or arbitrary headers.
    return language ? canonicalLocale(language.trim()) : undefined;
}

function withStreamLanguage(url: URL, configured: boolean, language?: string): URL {
    if (language) url.searchParams.set(streamLocaleParameter, language);
    else if (configured) url.searchParams.delete(streamLocaleParameter);
    return url;
}

const scopeIds = new WeakMap<object, number>();
let nextScopeId = 0;

function scopeId(scope?: object): number {
    if (!scope) return 0;
    const id = scopeIds.get(scope) ?? ++nextScopeId;
    scopeIds.set(scope, id);
    return id;
}

// ---- Multiplexed mode: centralized endpoint, multiple queries share connections ----

/**
 * Maximum number of SSE hub connections that fits safely within the HTTP/1.1 browser
 * per-origin connection limit (typically 6 for Chrome/Firefox). Each SSE EventSource
 * occupies one persistent connection slot indefinitely. Exceeding this cap blocks the
 * subscribe/unsubscribe POST requests that share the same pool, causing queries to hang.
 * Servers configured for HTTP/2 do not have this restriction.
 */
const MAX_SAFE_SSE_CONNECTIONS = 4;

function createMultiplexedConnection<TDataType>(descriptor: QueryConnectionDescriptor, isSSE: boolean, language?: string): IObservableQueryConnection<TDataType> {
    const transport = isSSE ? 'sse' : 'ws';
    const requestedCount = Globals.queryConnectionCount;
    const effectiveCount = isSSE ? Math.min(requestedCount, MAX_SAFE_SSE_CONNECTIONS) : requestedCount;

    if (isSSE && requestedCount > MAX_SAFE_SSE_CONNECTIONS) {
        console.warn(
            `[Arc] queryConnectionCount (${requestedCount}) exceeds the safe limit for SSE transport (${MAX_SAFE_SSE_CONNECTIONS}). ` +
            `HTTP/1.1 browsers allow at most 6 concurrent connections per origin; ` +
            `using more SSE connections blocks subscribe/unsubscribe requests, causing queries to hang. ` +
            `Capping at ${MAX_SAFE_SSE_CONNECTIONS}. Enable HTTP/2 on your server to use a higher connection count.`
        );
    }

    const locale = (descriptor.requestDefaults ?? Globals).locale;
    const scope = poolScope(descriptor, isSSE);
    const cacheKey = JSON.stringify([requestedCount, transport, descriptor.origin, descriptor.apiBasePath, descriptor.microservice, scope, language]);
    const hubFactory = isSSE
        ? () => createSseHub(descriptor, !!locale, language)
        : () => createWebSocketHub(descriptor, !!locale, language);
    const multiplexer = getOrCreateMultiplexer(hubFactory, cacheKey, effectiveCount, scope.some(value => value !== 0));

    return new MultiplexedObservableQueryConnection<TDataType>(multiplexer, descriptor.queryName);
}

function poolScope(descriptor: QueryConnectionDescriptor, isSSE: boolean): number[] {
    const locale = scopeId((descriptor.requestDefaults ?? Globals).locale);
    if (!isSSE) return [locale];
    // A scope must never borrow a different client's control POST headers.
    return [locale, descriptor.requestDefaults ? 1 : 0, scopeId(descriptor.requestDefaults?.httpHeadersCallback), scopeId(descriptor.httpHeadersCallback)];
}

function createSseHub(descriptor: QueryConnectionDescriptor, localized: boolean, language?: string): ServerSentEventHubConnection {
    const sseRoute = joinPaths(descriptor.apiBasePath, SSE_HUB_ROUTE);
    const sseUrl = UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, sseRoute);
    const subscribeRoute = joinPaths(descriptor.apiBasePath, SSE_SUBSCRIBE_ROUTE);
    const subscribeUrl = UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, subscribeRoute);
    const unsubscribeRoute = joinPaths(descriptor.apiBasePath, SSE_UNSUBSCRIBE_ROUTE);
    const unsubscribeUrl = UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, unsubscribeRoute);
    return new ServerSentEventHubConnection(
        withStreamLanguage(sseUrl, localized, language).toString(),
        subscribeUrl.toString(),
        unsubscribeUrl.toString(),
        descriptor.microservice,
        undefined,
        undefined,
        undefined,
        () => buildHttpHeaders(descriptor.requestDefaults, descriptor.httpHeadersCallback, { 'Content-Type': 'application/json' }),
    );
}

function createWebSocketHub(descriptor: QueryConnectionDescriptor, localized: boolean, language?: string): WebSocketHubConnection {
    const hubRoute = joinPaths(descriptor.apiBasePath, WS_HUB_ROUTE);
    const hubUrl = withStreamLanguage(UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, hubRoute), localized, language);
    const secure = hubUrl.protocol?.indexOf('https') === 0;
    const wsUrl = `${secure ? 'wss' : 'ws'}://${hubUrl.host}${hubUrl.pathname}${hubUrl.search}`;
    return new WebSocketHubConnection(wsUrl, descriptor.microservice);
}
