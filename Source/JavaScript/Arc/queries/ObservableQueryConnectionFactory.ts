// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { GetHttpHeaders } from '../GetHttpHeaders.js';
import { buildHttpHeaders, globalTransportDefaults } from '../buildHttpHeaders.js';
import type { ObservableQueryRequestOptions, RequestDefaults } from '../RequestDefaults.js';
import type { LocaleStore } from '../localization/index.js';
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
import { ServerSentEventHubConnection, type SseHubOptions } from './ServerSentEventHubConnection.js';
import { WebSocketHubConnection } from './WebSocketHubConnection.js';
import { MultiplexedObservableQueryConnection, ObservableQueryMultiplexer, WS_HUB_ROUTE, getOrCreateMultiplexer } from './ObservableQueryMultiplexer.js';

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
    const settings = descriptor.requestDefaults?.observableQuery ?? Globals;
    if (settings.queryTransportMethod === QueryTransportMethod.Polling) {
        return new PollingQueryConnection<TDataType>(
            buildDirectUrl(descriptor), descriptor.httpHeadersCallback ?? (() => ({})),
            descriptor.microservice, { ...Globals.queryPollingOptions, ...descriptor.pollingOptions }, descriptor.requestDefaults
        );
    }

    const locale = (descriptor.requestDefaults ?? Globals).locale;
    const language = locale && streamLanguage(descriptor);
    const isSSE = settings.queryTransportMethod === QueryTransportMethod.ServerSentEvents;

    if (settings.queryDirectMode) {
        return isSSE
            ? new ServerSentEventQueryConnection<TDataType>(withStreamLanguage(buildDirectUrl(descriptor), !!locale, language), descriptor.requestDefaults?.observableQuery)
            : new ObservableQueryConnection<TDataType>(withStreamLanguage(buildDirectUrl(descriptor), !!locale, language), descriptor.microservice);
    }

    return createMultiplexedConnection<TDataType>(descriptor, isSSE, language);
}

/**
 * Determines whether the selected transport connects to each query's own route rather than a hub.
 * @returns True for direct mode or HTTP polling.
 */
export function connectsToQueryRoute(defaults?: RequestDefaults): boolean {
    const settings = defaults?.observableQuery ?? Globals;
    return settings.queryDirectMode || settings.queryTransportMethod === QueryTransportMethod.Polling;
}

// ---- Direct mode: one connection per query, hitting the query's own URL ----

function buildDirectUrl(descriptor: QueryConnectionDescriptor): URL {
    const { route } = UrlHelpers.replaceRouteParameters(descriptor.route, descriptor.args as object);
    const actualRoute = joinPaths(descriptor.apiBasePath, route);
    return UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, actualRoute);
}

const streamLocaleParameter = '_cratisUiCulture';

function streamLanguage(descriptor: QueryConnectionDescriptor): string | undefined {
    const headers = buildHttpHeaders(descriptor.requestDefaults ?? globalTransportDefaults, descriptor.httpHeadersCallback);
    const language = Object.entries(headers).find(([name]) => name.toLowerCase() === 'accept-language')?.[1];
    // Native transports cannot carry an Accept-Language preference list or arbitrary headers.
    return language ? canonicalLocale(language.trim()) : undefined;
}

function withStreamLanguage(url: URL, configured: boolean, language?: string): URL {
    if (language) url.searchParams.set(streamLocaleParameter, language);
    else if (configured) url.searchParams.delete(streamLocaleParameter);
    return url;
}

const scopeIds = new WeakMap<LocaleStore, number>();
let nextScopeId = 0;

function scopeId(scope: LocaleStore): number {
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
    const settings = descriptor.requestDefaults?.observableQuery ?? Globals;
    const singleRequest = isSSE && (settings.querySingleRequestSubscribe ?? Globals.querySingleRequestSubscribe ?? servedOverMultiplexedHttp(descriptor.origin));
    // A request that subscribes while opening its stream cannot share a physical connection.
    const multiplexer = singleRequest
        ? dedicatedSseMultiplexer(descriptor, settings, language)
        : multiplexerFor(descriptor, isSSE, language);
    const getHeaders = isSSE ? () => buildHttpHeaders(
        descriptor.requestDefaults ?? globalTransportDefaults,
        descriptor.httpHeadersCallback,
        { 'Content-Type': 'application/json' },
    ) : undefined;

    return new MultiplexedObservableQueryConnection<TDataType>(multiplexer, descriptor.queryName, getHeaders);
}

function dedicatedSseMultiplexer(
    descriptor: QueryConnectionDescriptor,
    settings: ObservableQueryRequestOptions,
    language?: string,
): ObservableQueryMultiplexer {
    const localized = !!(descriptor.requestDefaults ?? Globals).locale;
    const options: SseHubOptions = {
        ...settings,
        querySingleRequestSubscribe: true,
        get eventSourceFactory() { return settings.eventSourceFactory; },
        get allowsUrlSubscription() {
            // A GET can't carry control headers (for example a tenant selector), even through a custom event source
            // factory, so any header supplied by callbacks keeps the control POST flow when the stream can't be POSTed.
            const defaults = descriptor.requestDefaults ?? globalTransportDefaults;
            return Object.keys(buildHttpHeaders(
                { httpHeadersCallback: defaults.httpHeadersCallback }, descriptor.httpHeadersCallback,
            )).length === 0;
        },
    };
    return new ObservableQueryMultiplexer(1, () => createSseHub(descriptor, localized, language, options),
        undefined, descriptor.requestDefaults?.observableQuery?.observableQueryTransferMode);
}

/**
 * Tells whether the page reached its server over HTTP/2 or HTTP/3, where many streams share one connection. Over HTTP/1.1 a browser
 * keeps about six connections per origin, and a stream for each subscription would use them all. When the browser does not report the
 * protocol, a page served over HTTPS counts as HTTP/2.
 * @param {string} origin The origin queries are sent to; empty for the page's own.
 * @returns {boolean} True when a stream per subscription is safe.
 */
export function servedOverMultiplexedHttp(origin: string): boolean {
    if (typeof location === 'undefined' || typeof performance === 'undefined') return false;
    if (origin && origin.length > 0) {
        try {
            if (new URL(origin, location.href).origin !== location.origin) return false;
        } catch {
            return false;
        }
    }

    const [navigation] = (performance.getEntriesByType?.('navigation') ?? []) as PerformanceNavigationTiming[];
    const protocol = navigation?.nextHopProtocol ?? '';
    if (protocol.length > 0) return protocol === 'h2' || protocol === 'h3' || protocol.startsWith('h3-');

    // Some browsers (Safari among them) do not report the protocol. A page served over HTTPS is almost always served over HTTP/2 or
    // HTTP/3, while a development server over plain HTTP is HTTP/1.1, where a stream per subscription would use up the connections.
    return location.protocol === 'https:';
}

function multiplexerFor(descriptor: QueryConnectionDescriptor, isSSE: boolean, language?: string) {
    const transport = isSSE ? 'sse' : 'ws';
    const scopedOptions = descriptor.requestDefaults?.observableQuery;
    const requestedCount = (scopedOptions ?? Globals).queryConnectionCount;
    const effectiveCount = connectionCount(isSSE, requestedCount);
    const locale = (descriptor.requestDefaults ?? Globals).locale;
    const key = `${requestedCount}|${transport}|${descriptor.origin}|${descriptor.apiBasePath}|${descriptor.microservice}`;
    const mode = scopedOptions?.observableQueryTransferMode;
    // Only native stream settings affect pooling. HTTP control headers belong to each subscription.
    const cacheKey = locale ? JSON.stringify([key, scopeId(locale), language, mode]) : JSON.stringify([key, mode]);
    const hubFactory = isSSE
        ? () => createSseHub(descriptor, !!locale, language)
        : () => createWebSocketHub(descriptor, !!locale, language);
    const poolOptions = mode === undefined ? !!locale : { transferMode: mode };
    return getOrCreateMultiplexer(hubFactory, mode === undefined && !locale ? key : cacheKey, effectiveCount, poolOptions);
}

function connectionCount(isSSE: boolean, requestedCount: number): number {
    if (!isSSE || requestedCount <= MAX_SAFE_SSE_CONNECTIONS) return requestedCount;
    console.warn(
        `[Arc] queryConnectionCount (${requestedCount}) exceeds the safe limit for SSE transport (${MAX_SAFE_SSE_CONNECTIONS}). ` +
        `HTTP/1.1 browsers allow at most 6 concurrent connections per origin; ` +
        `using more SSE connections blocks subscribe/unsubscribe requests, causing queries to hang. ` +
        `Capping at ${MAX_SAFE_SSE_CONNECTIONS}. Enable HTTP/2 on your server to use a higher connection count.`
    );
    return MAX_SAFE_SSE_CONNECTIONS;
}

function createSseHub(
    descriptor: QueryConnectionDescriptor,
    localized: boolean,
    language?: string,
    options = descriptor.requestDefaults?.observableQuery,
): ServerSentEventHubConnection {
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
        undefined, undefined, undefined, undefined,
        options,
    );
}

function createWebSocketHub(descriptor: QueryConnectionDescriptor, localized: boolean, language?: string): WebSocketHubConnection {
    const hubRoute = joinPaths(descriptor.apiBasePath, WS_HUB_ROUTE);
    const hubUrl = withStreamLanguage(UrlHelpers.createUrlFrom(descriptor.origin, descriptor.apiBasePath, hubRoute), localized, language);
    const secure = hubUrl.protocol?.indexOf('https') === 0;
    const wsUrl = `${secure ? 'wss' : 'ws'}://${hubUrl.host}${hubUrl.pathname}${hubUrl.search}`;
    return new WebSocketHubConnection(wsUrl, descriptor.microservice);
}
