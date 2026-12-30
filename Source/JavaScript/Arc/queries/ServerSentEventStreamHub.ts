// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../Globals.js';
import { buildHttpHeaders, globalTransportDefaults } from '../buildHttpHeaders.js';
import type { GetHttpHeaders } from '../GetHttpHeaders.js';
import { AbandonedConnection } from './AbandonedConnection.js';
import { ConnectionProof } from './ConnectionProof.js';
import { FetchEventSource } from './FetchEventSource.js';
import { HubConnectionKeepAlive } from './HubConnectionKeepAlive.js';
import type { IObservableQueryHubConnection } from './IObservableQueryHubConnection.js';
import type { IReconnectPolicy } from './IReconnectPolicy.js';
import type { DataReceived } from './ObservableQueryConnection.js';
import { PageCacheSuspension } from './PageCacheSuspension.js';
import { QueryResult } from './QueryResult.js';
import { ReconnectPolicy } from './ReconnectPolicy.js';
import { UnavailableRetry } from './UnavailableRetry.js';
import { type HubMessage, HubMessageType, type SubscriptionRequest } from './WebSocketHubConnection.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/** How long changes to the set of live queries are gathered before a stream opens with them, so a screen that opens several opens one. */
export const GATHER_MS = 50;

/** How many keep-alive intervals of silence are tolerated before a stream is taken for dead. */
const IDLE_THRESHOLD_FACTOR = 2;

/**
 * Answers that say the server cannot open a stream with its subscriptions: a server from before it could (404, 405, 501), or a request
 * it does not take (400, 413, 415). Retrying will not change them, so the hub moves its queries to the shared stream instead.
 */
const STREAM_UNSUPPORTED = new Set([400, 404, 405, 413, 415, 501]);

/** Answers that refuse the caller. Every query on the stream is told it is not authorized. */
const STREAM_REFUSED = new Set([401, 403]);

/** The stream URLs whose server answered that it cannot open a stream with its subscriptions; later hubs go straight to the shared stream. */
const unsupportedServers = new Set<string>();

interface StreamSubscription {
    readonly request: SubscriptionRequest;
    readonly callback: DataReceived<any>;
    readonly getHeaders?: GetHttpHeaders;
    readonly unavailableRetry: UnavailableRetry;
    revision: number;
}

/** What the hub reads a stream through; {@link FetchEventSource} by default. */
export interface StreamSource {
    readonly readyState: number;
    onopen: (() => void) | null;
    onmessage: ((data: string) => void) | null;
    onerror: ((status: number | undefined) => void) | null;
    close(): void;
}

/** Opens a stream: a POST to the URL with the headers and the JSON body. */
export type OpenStream = (url: string, headers: Record<string, string>, body: string) => StreamSource;

interface Stream {
    readonly key: string;
    readonly members: ReadonlyMap<string, number>;
    readonly source: StreamSource;
    readonly keepAlive: HubConnectionKeepAlive;
    connectTimer?: ReturnType<typeof setTimeout>;
    connected: boolean;
    supportsUnavailable: boolean;

    /** The stream this one replaces, which keeps delivering until this one is connected. */
    replaces?: Stream;
}

/** Settings of {@link ServerSentEventStreamHub}, for tests and tuning. */
export interface ServerSentEventStreamHubSettings {
    /** How long changes are gathered before a stream opens. */
    readonly gatherMs?: number;
    /** The keep-alive cadence to assume until the server advertises its own. */
    readonly keepAliveIntervalMs?: number;
    /** How long to wait for the Connected message once a stream opened. */
    readonly connectTimeoutMs?: number;
    /** The reconnect policy. */
    readonly policy?: IReconnectPolicy;
    /** The headers of a query that has none of its own. */
    readonly getHeaders?: GetHttpHeaders;
    /** Opens a stream; a {@link FetchEventSource} by default. */
    readonly openStream?: OpenStream;
}

/**
 * The live queries of one browser tab over server-sent events, on one stream that carries its own subscriptions.
 *
 * The stream is opened with a POST whose body holds every live query, and the server keeps those subscriptions with the stream. No later
 * request has to reach the server that holds it, so it works behind any load balancer without affinity. When the set of queries changes, a
 * new stream opens with the whole set, after a short gathering window, and the old one is closed once the new one is connected. Queries
 * with other headers (for example another tenant) get a stream of their own.
 *
 * A server that cannot open a stream with its subscriptions answers 404 or 405, and the queries move to the shared stream with subscribe
 * requests that {@link createFallback} gives.
 */
export class ServerSentEventStreamHub implements IObservableQueryHubConnection {
    private readonly _subscriptions = new Map<string, StreamSubscription>();
    private readonly _streams = new Map<string, Stream>();
    private readonly _policy: IReconnectPolicy;
    private readonly _proof: ConnectionProof;
    private readonly _abandoned = new AbandonedConnection(() => this.tryAgain());
    private readonly _pageCache = new PageCacheSuspension(() => this.suspend(), () => this.tryAgain());
    private readonly _getHeaders: GetHttpHeaders;
    private readonly _gatherMs: number;
    private readonly _keepAliveIntervalMs: number;
    private readonly _connectTimeoutMs: number;
    private readonly _openStream: OpenStream;
    private _fallback?: IObservableQueryHubConnection;
    private _gatherTimer?: ReturnType<typeof setTimeout>;
    private _nextRevision = 0;

    /**
     * Initializes a new instance of {@link ServerSentEventStreamHub}.
     * @param {string} _sseUrl The SSE hub endpoint URL (e.g. `http://localhost:5000/.cratis/queries/sse`).
     * @param {string} _microservice The microservice name to pass as a query argument.
     * @param {Function} _createFallback Creates the shared stream with subscribe requests, for a server that cannot take the subscriptions.
     * @param {ServerSentEventStreamHubSettings} settings Optional settings.
     */
    constructor(
        private readonly _sseUrl: string,
        private readonly _microservice: string,
        private readonly _createFallback: () => IObservableQueryHubConnection,
        settings: ServerSentEventStreamHubSettings = {},
    ) {
        this._policy = settings.policy ?? new ReconnectPolicy();
        this._proof = new ConnectionProof(this._policy);
        this._getHeaders = settings.getHeaders ?? (() => buildHttpHeaders(globalTransportDefaults, undefined, { 'Content-Type': 'application/json' }));
        this._gatherMs = settings.gatherMs ?? GATHER_MS;
        this._keepAliveIntervalMs = settings.keepAliveIntervalMs ?? 30000;
        this._connectTimeoutMs = settings.connectTimeoutMs ?? 15000;
        this._openStream = settings.openStream ?? ((url, headers, body) => new FetchEventSource(url, headers, body));
    }

    /** @inheritdoc */
    get queryCount(): number {
        return this._fallback?.queryCount ?? this._subscriptions.size;
    }

    /** @inheritdoc */
    get isConnected(): boolean {
        if (this._fallback) return this._fallback.isConnected;
        return this._streams.size > 0 && [...this._streams.values()].every(stream => stream.connected);
    }

    /** @inheritdoc */
    get lastPingLatency(): number {
        return this._fallback?.lastPingLatency ?? 0;
    }

    /** @inheritdoc */
    get averageLatency(): number {
        return this._fallback?.averageLatency ?? 0;
    }

    /** @inheritdoc */
    subscribe(queryId: string, request: SubscriptionRequest, callback: DataReceived<any>, getHeaders?: GetHttpHeaders): void {
        if (!this._fallback && unsupportedServers.has(this._sseUrl)) this.fallBack();
        if (this._fallback) {
            this._fallback.subscribe(queryId, request, callback, getHeaders);
            return;
        }

        this._subscriptions.get(queryId)?.unavailableRetry.cancel();
        this._subscriptions.set(queryId, { request, callback, getHeaders, unavailableRetry: new UnavailableRetry(), revision: this.nextRevision() });
        this._pageCache.start();
        if (this._abandoned.clear()) this._policy.reset();
        this.gather();
    }

    /** @inheritdoc */
    unsubscribe(queryId: string): void {
        if (this._fallback) {
            this._fallback.unsubscribe(queryId);
            return;
        }

        this._subscriptions.get(queryId)?.unavailableRetry.cancel();
        if (!this._subscriptions.delete(queryId)) return;
        if (this._subscriptions.size === 0) {
            this.closeAll();
            return;
        }

        this.gather();
    }

    /** @inheritdoc */
    dispose(): void {
        this._fallback?.dispose();
        for (const subscription of this._subscriptions.values()) subscription.unavailableRetry.cancel();
        this._subscriptions.clear();
        this.closeAll();
    }

    private gather(): void {
        if (this._gatherTimer !== undefined) return;
        this._gatherTimer = setTimeout(() => {
            this._gatherTimer = undefined;
            this.refresh();
        }, this._gatherMs);
    }

    /** Opens a stream for each set of queries that no open stream carries as they are, and closes the streams no query needs. */
    private refresh(): void {
        if (this._fallback || this._pageCache.isSuspended) return;

        const wanted = new Map<string, { headers: Record<string, string>; members: Map<string, number> }>();
        for (const [queryId, subscription] of this._subscriptions) {
            if (subscription.unavailableRetry.pending) continue;
            // Headers lowercases the names, so the same headers give the same key whatever their case or order.
            const headers: Record<string, string> = {};
            new Headers((subscription.getHeaders ?? this._getHeaders)()).forEach((value, name) => headers[name] = value);
            const key = JSON.stringify(Object.entries(headers).sort(([a], [b]) => a.localeCompare(b)));
            const group = wanted.get(key) ?? { headers, members: new Map<string, number>() };
            group.members.set(queryId, subscription.revision);
            wanted.set(key, group);
        }

        for (const [key, stream] of [...this._streams]) {
            if (wanted.has(key)) continue;
            this.close(stream);
            this._streams.delete(key);
        }

        for (const [key, { headers, members }] of wanted) {
            const current = this._streams.get(key);
            if (current && current.source.readyState !== FetchEventSource.CLOSED && sameMembers(current.members, members)) continue;
            this.open(key, headers, members, current);
        }
    }

    private open(key: string, headers: Record<string, string>, members: Map<string, number>, current?: Stream): void {
        // A replacement that never connected is replaced in turn; the stream that keeps delivering is the last one that connected.
        let replaces = current;
        if (current && !current.connected) {
            replaces = current.replaces;
            current.replaces = undefined;
            this.close(current);
        }

        const body = JSON.stringify({
            subscriptions: [...members].map(([queryId, revision]) => ({ queryId, request: this._subscriptions.get(queryId)!.request, revision })),
        });
        const source = this._openStream(this.streamUrl(), headers, body);
        const stream: Stream = {
            key,
            members,
            source,
            replaces,
            connected: false,
            supportsUnavailable: false,
            keepAlive: new HubConnectionKeepAlive(this._keepAliveIntervalMs, () => this.fail(stream, undefined), this._keepAliveIntervalMs * IDLE_THRESHOLD_FACTOR),
        };
        this._streams.set(key, stream);

        source.onopen = () => {
            if (!this.isLive(stream)) return;
            stream.keepAlive.start();
            stream.connectTimer = setTimeout(() => {
                if (this.isLive(stream) && !stream.connected) this.fail(stream, undefined);
            }, this._connectTimeoutMs);
        };
        source.onmessage = data => {
            if (!this.isLive(stream)) return;
            stream.keepAlive.recordActivity();
            this.handleMessage(stream, data);
        };
        source.onerror = status => this.fail(stream, status);
    }

    private handleMessage(stream: Stream, data: string): void {
        let message: HubMessage;
        try {
            message = JSON.parse(data) as HubMessage;
        } catch (error) {
            console.error('SSE stream: error parsing message', error);
            return;
        }

        switch (message.type) {
            case HubMessageType.Connected:
                this.connected(stream, message);
                break;
            case HubMessageType.QueryResult: {
                const result = message.payload as QueryResult<any>;
                this.deliver(stream, message, result, result?.isValid === false);
                break;
            }
            case HubMessageType.Unauthorized:
                console.warn('SSE stream: query unauthorized', message.queryId);
                this.deliver(stream, message, QueryResult.unauthorized(), true);
                break;
            case HubMessageType.Error:
                console.error('SSE stream: query error', message.queryId, message.payload);
                this.deliver(stream, message, errorResult(message.payload as string), false);
                break;
            case HubMessageType.Unavailable:
                this.unavailable(stream, message);
                break;
        }
    }

    private connected(stream: Stream, message: HubMessage): void {
        stream.connected = true;
        stream.supportsUnavailable = message.supportsUnavailable === true;
        clearTimeout(stream.connectTimer);
        if (stream.replaces) {
            this.close(stream.replaces);
            stream.replaces = undefined;
        }

        const interval = message.keepAliveIntervalMs;
        if (interval !== undefined && interval <= 0) {
            // Keep-alive switched off on the server: silence is expected. A lost stream still ends the request.
            stream.keepAlive.stop();
        } else if (interval !== undefined) {
            stream.keepAlive.reconfigure(interval, interval * IDLE_THRESHOLD_FACTOR);
        }
        this._proof.begin();
    }

    private deliver(stream: Stream, message: HubMessage, result: QueryResult<any>, terminal: boolean): void {
        const subscription = this.subscriptionFor(stream, message);
        if (!subscription) return;

        if (terminal) {
            subscription.unavailableRetry.cancel();
            this._subscriptions.delete(message.queryId!);
        } else if (!subscription.unavailableRetry.accepts(result)) {
            return;
        }

        this._proof.consider(result);
        subscription.callback(result);
        if (this._subscriptions.size === 0) this.closeAll();
    }

    private unavailable(stream: Stream, message: HubMessage): void {
        if (!stream.supportsUnavailable) return;
        const subscription = this.subscriptionFor(stream, message);
        if (!subscription) return;

        // The server ended this subscription and asked for it again later. It comes back on a new stream with a new revision.
        subscription.unavailableRetry.schedule(() => {
            if (this._subscriptions.get(message.queryId!) !== subscription) return;
            subscription.revision = this.nextRevision();
            this.refresh();
        });
    }

    private subscriptionFor(stream: Stream, message: HubMessage): StreamSubscription | undefined {
        if (!message.queryId || !this.isLive(stream)) return undefined;
        const subscription = this._subscriptions.get(message.queryId);
        if (!subscription || message.revision !== subscription.revision || stream.members.get(message.queryId) !== subscription.revision) return undefined;
        return subscription;
    }

    private fail(stream: Stream, status: number | undefined): void {
        if (!this.isLive(stream)) return;

        if (status !== undefined && STREAM_UNSUPPORTED.has(status) && !stream.connected) {
            console.warn('SSE stream: the server cannot open a stream with its subscriptions; using the shared stream', status, this._sseUrl);
            unsupportedServers.add(this._sseUrl);
            this.fallBack();
            return;
        }

        const current = this._streams.get(stream.key)!;
        if (current !== stream) {
            // The stream being replaced ended; its replacement carries on.
            current.replaces = undefined;
            this.close(stream);
            return;
        }

        const previous = stream.replaces;
        stream.replaces = undefined;
        this.close(stream);
        if (previous) {
            // The replacement failed while the stream it replaces still delivers. Keep that one, and try the replacement again.
            this._streams.set(stream.key, previous);
        } else {
            this._streams.delete(stream.key);
        }

        if (status !== undefined && STREAM_REFUSED.has(status)) {
            console.warn('SSE stream: the server refused the caller', status, this._sseUrl);
            for (const queryId of stream.members.keys()) {
                const subscription = this._subscriptions.get(queryId);
                if (!subscription) continue;
                subscription.unavailableRetry.cancel();
                this._subscriptions.delete(queryId);
                subscription.callback(QueryResult.unauthorized());
            }
            if (this._subscriptions.size === 0) this.closeAll();
            return;
        }

        if (this._pageCache.isSuspended) return;
        console.warn('SSE stream: lost; opening it again', status, this._sseUrl);
        const scheduled = this._policy.schedule(() => this.refresh(), this._sseUrl);
        if (!scheduled) this._abandoned.abandon(this._subscriptions);
    }

    private fallBack(): void {
        const subscriptions = [...this._subscriptions];
        this._subscriptions.clear();
        this.closeAll();
        this._fallback = this._createFallback();
        for (const [queryId, subscription] of subscriptions) {
            subscription.unavailableRetry.cancel();
            this._fallback.subscribe(queryId, subscription.request, subscription.callback, subscription.getHeaders);
        }
    }

    private tryAgain(): void {
        this._policy.reset();
        this.refresh();
    }

    /** Closes the streams while the page is in the back/forward cache. The queries stay, and open again when the page is shown. */
    private suspend(): void {
        clearTimeout(this._gatherTimer);
        this._gatherTimer = undefined;
        this._policy.cancel();
        for (const stream of this._streams.values()) this.close(stream);
        this._streams.clear();
    }

    private closeAll(): void {
        clearTimeout(this._gatherTimer);
        this._gatherTimer = undefined;
        this._pageCache.stop();
        this._policy.cancel();
        this._policy.reset();
        this._abandoned.clear();
        this._proof.end();
        for (const stream of this._streams.values()) this.close(stream);
        this._streams.clear();
    }

    private close(stream: Stream): void {
        clearTimeout(stream.connectTimer);
        stream.keepAlive.stop();
        stream.source.onopen = null;
        stream.source.onmessage = null;
        stream.source.onerror = null;
        stream.source.close();
        if (stream.replaces) this.close(stream.replaces);
        stream.replaces = undefined;
    }

    /** Tells whether a stream is the current one for its headers, or the one the current one is about to replace. */
    private isLive(stream: Stream): boolean {
        const current = this._streams.get(stream.key);
        return current === stream || current?.replaces === stream;
    }

    private streamUrl(): string {
        let url = this._sseUrl + (this._sseUrl.includes('?') ? '&' : '?') + 'supportsUnavailable=true';
        if (this._microservice?.length > 0) {
            url += `&${Globals.microserviceWSQueryArgument}=${encodeURIComponent(this._microservice)}`;
        }
        return url;
    }

    private nextRevision(): number {
        return ++this._nextRevision;
    }
}

/**
 * Forgets which servers could not open a stream with its subscriptions. For specs.
 * @internal
 */
export function forgetUnsupportedStreamServers(): void {
    unsupportedServers.clear();
}

function sameMembers(first: ReadonlyMap<string, number>, second: ReadonlyMap<string, number>): boolean {
    if (first.size !== second.size) return false;
    for (const [queryId, revision] of first) {
        if (second.get(queryId) !== revision) return false;
    }
    return true;
}

function errorResult(message: string): QueryResult<any> {
    return new QueryResult(
        {
            data: undefined,
            isSuccess: false,
            isReady: true,
            isAuthorized: true,
            isValid: true,
            hasExceptions: true,
            validationResults: [],
            exceptionMessages: [message],
            exceptionStackTrace: '',
            paging: { totalItems: 0, totalPages: 0, page: 0, size: 0 },
        },
        Object,
        false,
    );
}
