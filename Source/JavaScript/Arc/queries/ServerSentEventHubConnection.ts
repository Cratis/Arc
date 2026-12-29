// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../Globals.js';
import type { ObservableQueryRequestOptions } from '../RequestDefaults.js';
import { buildHttpHeaders, globalTransportDefaults } from '../buildHttpHeaders.js';
import type { GetHttpHeaders } from '../GetHttpHeaders.js';
import { UnavailableRetry } from './UnavailableRetry.js';
import type { IObservableQueryHubConnection } from './IObservableQueryHubConnection.js';
import type { DataReceived } from './ObservableQueryConnection.js';
import { HubConnectionKeepAlive } from './HubConnectionKeepAlive.js';
import type { IReconnectPolicy } from './IReconnectPolicy.js';
import { ReconnectPolicy } from './ReconnectPolicy.js';
import { QueryResult } from './QueryResult.js';
import { AbandonedConnection } from './AbandonedConnection.js';
import { ConnectionProof } from './ConnectionProof.js';
import { PageCacheSuspension } from './PageCacheSuspension.js';
import { FetchEventSource, type FetchEventSourceRequest } from './FetchEventSource.js';
import {
    type HubMessage,
    HubMessageType,
    type SubscriptionRequest,
} from './WebSocketHubConnection.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

type SseHubMessage = HubMessage & { supportsSingleRequestSubscribe?: boolean };

/** What the hub reads its messages from: the browser's EventSource, or a {@link FetchEventSource} that carries a body. */
type HubStream = Pick<EventSource, 'readyState' | 'close'> & {
    onopen: ((event: Event) => unknown) | null;
    onmessage: ((event: MessageEvent) => unknown) | null;
    onerror: ((event: Event) => unknown) | null;
    readonly status?: number;
};

/** Settings of a hub that opens one stream per subscription. */
export type SseHubOptions = ObservableQueryRequestOptions & {
    /**
     * Whether the subscription may travel in the URL of a GET, which carries no headers of its own. Only used when the
     * stream cannot be opened by a POST: a custom event source factory is configured, or the server does not take the POST.
     */
    readonly allowsUrlSubscription?: boolean;
};

/** The statuses that say a server has no POST stream, which servers before it answer with. */
const POST_STREAM_UNSUPPORTED = new Set([404, 405, 501]);

/** The statuses that say the caller may not open the stream at all. */
const STREAM_REFUSED = new Set([401, 403]);

function canStreamFetch(): boolean {
    return typeof fetch === 'function' && typeof ReadableStream === 'function' && typeof TextDecoder === 'function';
}

// Kestrel's 8,192-byte limit covers the whole request line and headers, so leave generous room for them.
const MAX_INITIAL_SUBSCRIPTION_BYTES = 4 * 1024;

interface ActiveSubscription {
    request: SubscriptionRequest;
    callback: DataReceived<any>;
    revision: number;
    readonly unavailableRetry: UnavailableRetry;
    getHeaders?: GetHttpHeaders;
}

/**
 * How many keep-alive intervals of silence are tolerated before the connection is considered dead.
 *
 * The server guarantees a message every interval, so this is pure slack for latency and jitter.
 * It must stay above 1 — a threshold at or below the server's own cadence makes the client and
 * server timers race, and the client tears down connections the server considers healthy.
 */
const IDLE_THRESHOLD_FACTOR = 2;

/** Maximum number of subscribe retries before falling back to a full SSE reconnect. */
const SUBSCRIBE_MAX_RETRIES = 3;

/** Base delay between subscribe retries; multiplied by the attempt number. */
const SUBSCRIBE_RETRY_DELAY_MS = 200;

interface SubscribeTarget {
    queryId: string;
    subscription: ActiveSubscription;
    connectionId: string;
    attempt: number;
}

/**
 * A multiplexed SSE hub connection that uses EventSource for server→client streaming
 * and fetch POST requests for client→server subscribe/unsubscribe commands.
 *
 * Protocol:
 * 1. Open EventSource to the SSE hub endpoint.
 * 2. Server sends a {@link HubMessageType.Connected} message with the connection identifier.
 * 3. Client sends POST to subscribe/unsubscribe endpoints using the connection identifier.
 * 4. Server streams {@link HubMessageType.QueryResult} messages tagged with queryId.
 * 5. When EventSource closes, server cleans up all subscriptions for this connection.
 */
export class ServerSentEventHubConnection implements IObservableQueryHubConnection {
    private _eventSource?: HubStream;
    private _postStreamUnsupported = false;
    private _connectionId?: string;
    private _disconnected = false;
    private _subscriptions: Map<string, ActiveSubscription> = new Map();
    private _pendingSubscriptions: Map<string, ActiveSubscription> = new Map();
    private _lastPongLatency: number = 0;
    private _latencySamples: number[] = [];
    private _connectTimeoutTimer?: ReturnType<typeof setTimeout>;
    private _nextRevision = 0;
    private _supportsSubscriptionRevisions = false;
    private _supportsUnavailable = false;
    private _usingSingleRequestSubscribe = false;
    private _openedWithInitialSubscription = false;
    private _initialSubscriptionRefused = false;
    private _initialSubscriptionRetriedAfterFailure = false;
    private _initialSubscriptionPermanentlyRefused = false;
    private readonly _keepAlive: HubConnectionKeepAlive;
    private readonly _proof: ConnectionProof;
    private readonly _abandoned = new AbandonedConnection(() => this.ensureConnected());
    private readonly _pageCache = new PageCacheSuspension(() => this.suspend(), () => this.resume());

    /**
     * Initializes a new instance of {@link ServerSentEventHubConnection}.
     * @param {string} _sseUrl The SSE hub endpoint URL (e.g. `http://localhost:5000/.cratis/queries/sse`).
     * @param {string} _subscribeUrl The subscribe POST endpoint URL.
     * @param {string} _unsubscribeUrl The unsubscribe POST endpoint URL.
     * @param {string} _microservice The microservice name to pass as a query argument.
     * @param {number} keepAliveIntervalMs The keep-alive cadence to assume until the server advertises
     *   its own on the {@link HubMessageType.Connected} message (default: 30 000 ms). The connection is
     *   considered stale after {@link IDLE_THRESHOLD_FACTOR} times this without any server message.
     * @param {number} _connectTimeoutMs How long to wait for the {@link HubMessageType.Connected}
     *   message after the HTTP connection opens before giving up and retrying (default: 15 000 ms).
     * @param {IReconnectPolicy} _policy The reconnect policy to use (default: {@link ReconnectPolicy}).
     */
    constructor(
        private readonly _sseUrl: string,
        private readonly _subscribeUrl: string,
        private readonly _unsubscribeUrl: string,
        private readonly _microservice: string,
        keepAliveIntervalMs: number = 30000,
        private readonly _connectTimeoutMs: number = 15000,
        private readonly _policy: IReconnectPolicy = new ReconnectPolicy(),
        private readonly _getHeaders: GetHttpHeaders = () => buildHttpHeaders(globalTransportDefaults, undefined, { 'Content-Type': 'application/json' }),
        private readonly _options?: SseHubOptions,
    ) {
        // SSE is server→client only: the client cannot send pings. Instead we watch for
        // inactivity — if the server stops sending messages (including its own keep-alive
        // pings) for the entire idle threshold, the connection is stale and we reconnect.
        //
        // The server guarantees a message at least every keep-alive interval, so the threshold
        // only has to absorb network latency, timer jitter and server-side scheduling hiccups.
        // A hard TCP drop surfaces immediately through `onerror`, so this watchdog only needs to
        // catch silent black-holes — that makes a generous tolerance strictly better than a tight
        // one, which would tear down healthy connections.
        //
        // The interval below is only the starting assumption; the server advertises its real
        // cadence on the Connected message and {@link handleConnected} reconfigures from it.
        this._proof = new ConnectionProof(_policy);
        this._keepAlive = new HubConnectionKeepAlive(
            keepAliveIntervalMs,
            () => {
                if (!this._disconnected && this._subscriptions.size > 0) {
                    console.warn(
                        'SSE hub: no messages received; reconnecting',
                        this._keepAlive.idleThresholdMs,
                        this._sseUrl,
                    );
                    this.reconnect();
                }
            },
            keepAliveIntervalMs * IDLE_THRESHOLD_FACTOR,
        );
    }

    /** @inheritdoc */
    get queryCount(): number {
        return this._subscriptions.size;
    }

    /** @inheritdoc */
    get isConnected(): boolean {
        return (
            this._connectionId !== undefined &&
            this._eventSource?.readyState === EventSource.OPEN
        );
    }

    /** @inheritdoc */
    get lastPingLatency(): number {
        return this._lastPongLatency;
    }

    /** @inheritdoc */
    get averageLatency(): number {
        if (this._latencySamples.length === 0) return 0;
        return (
            this._latencySamples.reduce((a, b) => a + b, 0) / this._latencySamples.length
        );
    }

    /** @inheritdoc */
    subscribe(
        queryId: string,
        request: SubscriptionRequest,
        callback: DataReceived<any>,
        getHeaders?: GetHttpHeaders,
    ): void {
        this._subscriptions.get(queryId)?.unavailableRetry.cancel();
        const sub: ActiveSubscription = {
            request,
            callback,
            getHeaders,
            revision: this.getNextRevision(),
            unavailableRetry: new UnavailableRetry(),
        };
        this._subscriptions.set(queryId, sub);

        this.ensureConnected();

        if (this._connectionId) {
            this.sendSubscribe(queryId, sub);
        } else {
            // Not yet connected, queue for when Connected message arrives.
            this._pendingSubscriptions.set(queryId, sub);
        }
    }

    /** @inheritdoc */
    unsubscribe(queryId: string): void {
        const subscription = this._subscriptions.get(queryId);
        subscription?.unavailableRetry.cancel();
        this._subscriptions.delete(queryId);
        this._pendingSubscriptions.delete(queryId);

        if (subscription && !this._usingSingleRequestSubscribe) {
            this.sendUnsubscribe(queryId, subscription);
        }

        if (this._subscriptions.size === 0) {
            this.close();
        }
    }

    /** @inheritdoc */
    dispose(): void {
        this._disconnected = true;
        for (const subscription of this._subscriptions.values()) subscription.unavailableRetry.cancel();
        this._subscriptions.clear();
        this._pendingSubscriptions.clear();
        this._pageCache.stop();
        this._policy.cancel();
        // The next subscriber starts afresh, and does not inherit the attempts made for the ones that left.
        this._abandoned.clear();
        this._policy.reset();
        this._keepAlive.stop();
        this.clearConnectTimeout();
        this.detachAndCloseEventSource();
        this._connectionId = undefined;
        this._supportsUnavailable = false;
    }

    private detachAndCloseEventSource(): void {
        this._proof.end();
        const eventSource = this._eventSource;
        if (!eventSource) return;

        eventSource.onopen = null;
        eventSource.onmessage = null;
        eventSource.onerror = null;
        eventSource.close();

        if (this._eventSource === eventSource) {
            this._eventSource = undefined;
        }
    }

    private ensureConnected(): void {
        if (this._disconnected) {
            this._disconnected = false;
        }

        this._pageCache.start();
        if (this._pageCache.isSuspended) return;

        if (this._eventSource && this._eventSource.readyState !== EventSource.CLOSED) {
            return;
        }

        // An immediate subscription can win while a back-off callback is pending. Cancel that callback before
        // opening, and let openEventSource perform the same live-source guard for already-queued callbacks.
        this._policy.cancel();
        if (this._abandoned.clear()) this._policy.reset();
        this.openEventSource();
    }

    private close(): void {
        this._disconnected = true;
        this._pageCache.stop();
        this._policy.cancel();
        // The next subscriber starts afresh, and does not inherit the attempts made for the ones that left.
        this._abandoned.clear();
        this._policy.reset();
        this._keepAlive.stop();
        this.clearConnectTimeout();
        this.detachAndCloseEventSource();
        this._connectionId = undefined;
        this._supportsUnavailable = false;
    }

    /** Closes the stream while the page is in the back/forward cache. The subscriptions stay, to be restored later. */
    private suspend(): void {
        this._policy.cancel();
        this.retireEventSource();
    }

    private resume(): void {
        this._policy.reset();
        if (this._subscriptions.size === 0) return;
        this.queueSubscriptions();
        this.ensureConnected();
    }

    private openEventSource(): void {
        if (this._eventSource && this._eventSource.readyState !== EventSource.CLOSED) {
            return;
        }

        this._policy.cancel();
        // A stream the browser has closed can be replaced before its error is raised. Its timers must not outlive it.
        // Closing it again is not needed, and could run application code that disposes or subscribes.
        this._proof.end();
        this._keepAlive.stop();
        this.clearConnectTimeout();
        const url = this.buildEventSourceUrl();

        this._connectionId = undefined;
        this._supportsUnavailable = false;
        this._supportsSubscriptionRevisions = false;
        this._usingSingleRequestSubscribe = false;
        const posted = this.postedSubscription();
        const initialSubscription = posted ? undefined : this.encodeInitialSubscription();
        this._openedWithInitialSubscription = initialSubscription !== undefined;
        const eventSource: HubStream = posted
            ? new FetchEventSource(url, posted)
            : this.createEventSource(initialSubscription ? `${url}&subscribe=${initialSubscription}` : url);
        this._eventSource = eventSource;
        const sentSubscription = posted !== undefined || initialSubscription !== undefined;

        eventSource.onopen = () => {
            if (!this.isActiveSource(eventSource)) return;
            console.log('SSE hub connection established', url);
            this._keepAlive.start();
            this.startConnectTimeout(eventSource, url);
        };

        eventSource.onmessage = (event: MessageEvent) => {
            if (!this.isActiveSource(eventSource)) return;
            this._keepAlive.recordActivity();
            this.handleMessage(event.data as string, sentSubscription);
        };

        eventSource.onerror = () => {
            if (!this.isActiveSource(eventSource)) return;
            console.warn('SSE hub connection error', url);
            if (posted && !this._connectionId && this.refusedPostedStream(eventSource.status)) return;
            this.reconnect();
        };
    }

    /**
     * The request that opens a stream carrying its one subscription in the body. The subscription then lives on the instance that
     * serves the stream, so no later request has to reach that instance, and a header or a large argument changes nothing.
     * @returns {FetchEventSourceRequest | undefined} The request, or undefined when the stream is opened by a GET.
     */
    private postedSubscription(): FetchEventSourceRequest | undefined {
        if (this._postStreamUnsupported || this._subscriptions.size !== 1 || !this._options?.querySingleRequestSubscribe) return undefined;
        if (this._options.eventSourceFactory || !canStreamFetch()) return undefined;
        const [queryId, subscription] = this._subscriptions.entries().next().value!;
        if (subscription.unavailableRetry.pending) return undefined;
        return {
            method: 'POST',
            headers: (subscription.getHeaders ?? this._getHeaders)(),
            body: JSON.stringify({ queryId, request: subscription.request, revision: subscription.revision }),
        };
    }

    /**
     * Decides what a POST stream that failed before Connected means. A server that does not know the POST answers it like any
     * unknown route, and the hub falls back to the GET for the rest of its life. A refused caller is told, and nothing is retried.
     * Anything else, a lost connection or an instance that went away, is retried with the same POST.
     * @param {number | undefined} status The status of the response, if one arrived.
     * @returns {boolean} True when the failure was handled; false when the stream should be retried.
     */
    private refusedPostedStream(status?: number): boolean {
        if (status !== undefined && POST_STREAM_UNSUPPORTED.has(status)) {
            this._postStreamUnsupported = true;
            return false;
        }

        if (status === undefined || !STREAM_REFUSED.has(status)) return false;
        const [queryId, subscription] = this._subscriptions.entries().next().value ?? [];
        this.retireEventSource();
        if (queryId === undefined || subscription === undefined) return true;
        // No Connected message arrived, so the refusal carries no revision.
        this.handleUnauthorized({ type: HubMessageType.Unauthorized, queryId });
        return true;
    }

    private createEventSource(url: string): HubStream {
        const factory = (this._options ?? Globals).eventSourceFactory;
        return factory ? factory(url) : new EventSource(url);
    }

    private reconsiderInitialSubscription(sentInitialSubscription: boolean, serverSupportsIt: boolean): void {
        if (sentInitialSubscription) {
            // Only a stream the server confirmed as single-request restores the retry budget. A legacy replica that
            // accepted the GET but ignores the subscription must not rearm retries against a refusing replica.
            if (serverSupportsIt) this._initialSubscriptionRetriedAfterFailure = false;
            return;
        }

        // A failure before Connected cannot tell a refusal from a transient error. When the fallback connection reports
        // that the server supports single-request subscription, the next connection tries it once more.
        if (this._initialSubscriptionRefused && !this._initialSubscriptionPermanentlyRefused && serverSupportsIt) {
            this._initialSubscriptionRefused = false;
            this._initialSubscriptionRetriedAfterFailure = true;
        }
    }

    private encodeInitialSubscription(): string | undefined {
        if (this._initialSubscriptionRefused || this._subscriptions.size !== 1 || !this._options?.querySingleRequestSubscribe) return undefined;
        if (this._options.allowsUrlSubscription === false) return undefined;
        const [queryId, { request, revision, unavailableRetry }] = this._subscriptions.entries().next().value!;
        if (unavailableRetry.pending) return undefined;

        const bytes = new TextEncoder().encode(JSON.stringify({ queryId, request, revision }));
        // Unpadded base64url occupies ceil(4/3 * byte length) ASCII bytes.
        if (Math.ceil(bytes.length * 4 / 3) > MAX_INITIAL_SUBSCRIPTION_BYTES) return undefined;

        return btoa(String.fromCharCode(...bytes)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    }

    private buildEventSourceUrl(): string {
        let url = this._sseUrl + (this._sseUrl.includes('?') ? '&' : '?') + 'supportsUnavailable=true';
        if (this._microservice?.length > 0) {
            const param = `${Globals.microserviceWSQueryArgument}=${encodeURIComponent(this._microservice)}`;
            url += (url.includes('?') ? '&' : '?') + param;
        }
        return url;
    }

    private isActiveSource(eventSource: HubStream): boolean {
        return !this._disconnected && this._eventSource === eventSource;
    }

    /**
     * If the server does not send a Connected message within the timeout, the
     * connection is broken. Close and retry via the reconnect policy.
     * @param {HubStream} eventSource The source the timeout guards.
     * @param {string} url The URL used for diagnostics.
     */
    private startConnectTimeout(eventSource: HubStream, url: string): void {
        this.clearConnectTimeout();
        this._connectTimeoutTimer = setTimeout(() => {
            if (this.isActiveSource(eventSource) && !this._connectionId) {
                console.warn(
                    'SSE hub: no Connected message within timeout; retrying',
                    this._connectTimeoutMs,
                    url,
                );
                this.reconnect();
            }
        }, this._connectTimeoutMs);
    }

    private reconnect(): void {
        // The connection opens again with every subscription when the page is shown.
        if (this._pageCache.isSuspended) return;

        // A stream that carried the subscription and failed before Connected may have been refused by the server.
        // Use the control POST flow for the next connection rather than retrying the GET in a loop. A failure on the
        // single retry granted after a recovered fallback is treated as a refusal for the rest of this hub's life.
        if (this._openedWithInitialSubscription && !this._connectionId) {
            this._initialSubscriptionRefused = true;
            if (this._initialSubscriptionRetriedAfterFailure) this._initialSubscriptionPermanentlyRefused = true;
        }
        this.retireEventSource();
        this.queueSubscriptions();

        if (this._subscriptions.size === 0) return;

        const scheduled = this._policy.schedule(() => {
            if (!this._disconnected && this._subscriptions.size > 0) {
                this.ensureConnected();
            }
        }, this._sseUrl);
        if (!scheduled) this._abandoned.abandon(this._subscriptions);
    }

    private retireEventSource(): void {
        this._keepAlive.stop();
        this.clearConnectTimeout();

        // Detach before closing so callbacks already queued by the retired source are inert.
        this.detachAndCloseEventSource();
        this._connectionId = undefined;
        this._supportsUnavailable = false;
    }

    /** Moves all active subscriptions to pending so they re-subscribe when the next Connected message arrives. */
    private queueSubscriptions(): void {
        for (const [queryId, sub] of this._subscriptions) {
            this._pendingSubscriptions.set(queryId, sub);
        }
    }

    private clearConnectTimeout(): void {
        if (this._connectTimeoutTimer !== undefined) {
            clearTimeout(this._connectTimeoutTimer);
            this._connectTimeoutTimer = undefined;
        }
    }

    private handleMessage(rawData: string, sentInitialSubscription: boolean): void {
        try {
            const message = JSON.parse(rawData) as SseHubMessage;

            switch (message.type) {
                case HubMessageType.Connected:
                    this.handleConnected(message, sentInitialSubscription);
                    break;
                case HubMessageType.QueryResult:
                    this.handleQueryResult(message);
                    break;
                case HubMessageType.Ping:
                    // Server-sent keep-alive ping — activity already recorded in onmessage.
                    break;
                case HubMessageType.Unavailable:
                    this.handleUnavailable(message);
                    break;
                case HubMessageType.Unauthorized:
                    this.handleUnauthorizedMessage(message);
                    break;
                case HubMessageType.Error:
                    this.handleErrorMessage(message);
                    break;
            }
        } catch (error) {
            console.error('SSE hub: error parsing message', error);
        }
    }

    private handleUnauthorizedMessage(message: HubMessage): void {
        if (!this.isMessageForCurrentSubscription(message)) return;
        console.warn('SSE hub: query unauthorized', message.queryId);
        this.handleUnauthorized(message);
    }

    private handleErrorMessage(message: HubMessage): void {
        if (!this.isMessageForCurrentSubscription(message)) return;
        console.error('SSE hub: query error', message.queryId, message.payload);
        this.handleError(message);
    }

    private handleConnected(message: SseHubMessage, sentInitialSubscription: boolean): void {
        const connectionId = message.payload as string;
        const connectionIdChanged = this._connectionId !== connectionId;
        this._connectionId = connectionId;
        this._supportsUnavailable = message.supportsUnavailable === true;
        this._usingSingleRequestSubscribe = sentInitialSubscription && message.supportsSingleRequestSubscribe === true;
        this.reconsiderInitialSubscription(sentInitialSubscription, message.supportsSingleRequestSubscribe === true);
        this._supportsSubscriptionRevisions =
            message.supportsSubscriptionRevisions === true;
        console.log('SSE hub: connected', this._connectionId);

        // Connected message arrived — cancel the connect timeout.
        this.clearConnectTimeout();
        this._proof.begin();

        this.applyServerKeepAliveInterval(message.keepAliveIntervalMs);

        // The active collection is authoritative. A previous connection's subscribe POST may
        // still be in flight, so relying only on pending subscriptions can orphan a query when
        // the server assigns a new connection ID before that POST completes.
        if (connectionIdChanged && !this._usingSingleRequestSubscribe) {
            for (const [queryId, subscription] of this._subscriptions) {
                this.sendSubscribe(queryId, subscription);
            }
        }
        this._pendingSubscriptions.clear();
    }

    /**
     * Align the idle watchdog with the keep-alive cadence the server actually runs on.
     *
     * Without this the client assumes the default interval, so a server configured with a longer
     * interval — or with keep-alive switched off entirely — would look silent and be reconnected
     * on a loop even though it is perfectly healthy.
     * @param {number | undefined} serverIntervalMs The interval advertised by the server, if any.
     */
    private applyServerKeepAliveInterval(serverIntervalMs?: number): void {
        if (serverIntervalMs === undefined) return;

        // Keep-alive disabled server-side: silence is expected, so watching for it would guarantee
        // an endless reconnect loop. Hard drops still surface through `onerror`.
        if (serverIntervalMs <= 0) {
            this._keepAlive.stop();
            return;
        }

        this._keepAlive.reconfigure(
            serverIntervalMs,
            serverIntervalMs * IDLE_THRESHOLD_FACTOR,
        );
    }

    private handleQueryResult(message: HubMessage): void {
        const result = message.payload as QueryResult<any>;
        this.deliverResult(message, result, result?.isValid === false);
    }

    private handleError(message: HubMessage): void {
        const result = new QueryResult(
            {
                data: undefined,
                isSuccess: false,
                isReady: true,
                isAuthorized: true,
                isValid: true,
                hasExceptions: true,
                validationResults: [],
                exceptionMessages: [message.payload as string],
                exceptionStackTrace: '',
                paging: { totalItems: 0, totalPages: 0, page: 0, size: 0 },
            },
            Object,
            false,
        );
        this.deliverResult(message, result, false);
    }

    private handleUnauthorized(message: HubMessage): void {
        this.deliverResult(message, QueryResult.unauthorized(), true);
    }

    private deliverResult(message: HubMessage, result: QueryResult<any>, terminal: boolean): void {
        if (!message.queryId) return;

        const sub = this._subscriptions.get(message.queryId);
        if (!sub || !this.isMessageForCurrentSubscription(message)) return;

        if (terminal) {
            sub.unavailableRetry.cancel();
            this._subscriptions.delete(message.queryId);
            this._pendingSubscriptions.delete(message.queryId);
            if (this._usingSingleRequestSubscribe) this.close();
        } else if (!sub.unavailableRetry.accepts(result)) {
            return;
        }
        this._proof.consider(result);
        sub.callback(result);
    }

    private sendSubscribe(
        queryId: string,
        subscription: ActiveSubscription,
        attempt: number = 0,
    ): void {
        if (subscription.unavailableRetry.pending) return;
        if (!this._connectionId || this._disconnected) return;

        // Capture the connection ID and subscription instance so retries can detect whether
        // either has been replaced while this request is in flight.
        const connectionId = this._connectionId;

        const body: {
            connectionId: string;
            queryId: string;
            request: SubscriptionRequest;
            revision?: number;
        } = {
            connectionId,
            queryId,
            request: subscription.request,
        };
        if (this._supportsSubscriptionRevisions) {
            body.revision = subscription.revision;
        }

        const target: SubscribeTarget = { queryId, subscription, connectionId, attempt };

        fetch(this._subscribeUrl, {
            method: 'POST',
            headers: (subscription.getHeaders ?? this._getHeaders)(),
            body: JSON.stringify(body),
        })
            .then((response) => {
                if (!response.ok) {
                    this.handleSubscribeFailure(target, console.warn, response.status);
                }
            })
            .catch((error) => {
                this.handleSubscribeFailure(target, console.error, undefined, error);
            });
    }

    /**
     * Decide what to do after a failed subscribe POST: ignore it when obsolete, retry with back-off,
     * or fall back to a full reconnect once the retries are exhausted.
     *
     * The retry limit exists because in a round-robin load-balanced deployment the subscribe POST may
     * land on a different backend instance than the one holding the SSE connection. Retrying gives
     * the load balancer the chance to route a subsequent attempt to the correct instance without
     * tearing down the SSE connection unnecessarily. With N backend instances at most N-1 retries
     * are needed, so 3 retries covers deployments with up to 4 replicas.
     * @param {SubscribeTarget} target The subscribe attempt that failed.
     * @param {Function} exhaustedLog The logger used when the retries are exhausted.
     * @param {number | undefined} status The HTTP status, when the server responded.
     * @param {unknown} error The thrown error, when the request itself failed.
     */
    private handleSubscribeFailure(
        target: SubscribeTarget,
        exhaustedLog: (...data: unknown[]) => void,
        status?: number,
        error?: unknown,
    ): void {
        const { queryId, subscription, connectionId, attempt } = target;
        const detail = error === undefined ? [status] : [error];

        if (!this.isCurrentSubscription(queryId, subscription, connectionId)) {
            const reason = error === undefined ? 'returned a failure' : 'failed';
            console.warn(
                `SSE hub: subscribe POST ${reason} for an obsolete connection or subscription; ignoring`,
                queryId,
                ...detail,
            );
        } else if (attempt < SUBSCRIBE_MAX_RETRIES) {
            this.scheduleSubscribeRetry(target);
        } else {
            const tail = error === undefined ? [status, attempt + 1] : [attempt + 1, error];
            exhaustedLog(
                'SSE hub: subscribe POST failed after retries; reconnecting',
                queryId,
                ...tail,
            );
            this.reconnect();
        }
    }

    private scheduleSubscribeRetry(target: SubscribeTarget): void {
        const { queryId, subscription, connectionId, attempt } = target;
        setTimeout(() => {
            if (this.isCurrentSubscription(queryId, subscription, connectionId)) {
                this.sendSubscribe(queryId, subscription, attempt + 1);
            }
        }, SUBSCRIBE_RETRY_DELAY_MS * (attempt + 1));
    }

    private handleUnavailable(message: HubMessage): void {
        if (!this._supportsUnavailable || !this._supportsSubscriptionRevisions) return;
        if (!this.isMessageForCurrentSubscription(message)) return;

        const queryId = message.queryId!;
        const subscription = this._subscriptions.get(queryId)!;
        const retryOnNewStream = this._usingSingleRequestSubscribe;
        subscription.unavailableRetry.schedule(() => {
            // A new instance invalidates subscribe POST completions from the completed attempt.
            const retry = { ...subscription, revision: this.getNextRevision() };
            this._subscriptions.set(queryId, retry);
            if (retryOnNewStream) {
                // The server answered and asked for a retry, which has its own back-off. It is not a lost connection.
                this._policy.reset();
                this.reconnect();
            } else {
                this.sendSubscribe(queryId, retry);
            }
        });
    }

    private isMessageForCurrentSubscription(message: HubMessage): boolean {
        if (!message.queryId) return false;

        const subscription = this._subscriptions.get(message.queryId);
        if (!subscription) return false;

        if (!this._supportsSubscriptionRevisions) {
            return message.revision === undefined;
        }

        return (
            this.isValidRevision(message.revision) &&
            message.revision === subscription.revision
        );
    }

    private isCurrentSubscription(
        queryId: string,
        subscription: ActiveSubscription,
        connectionId: string,
    ): boolean {
        return (
            !this._disconnected &&
            this._connectionId === connectionId &&
            !subscription.unavailableRetry.pending &&
            this._subscriptions.get(queryId) === subscription
        );
    }

    private getNextRevision(): number {
        if (this._nextRevision >= Number.MAX_SAFE_INTEGER) {
            throw new RangeError(
                'SSE hub subscription revision exhausted the safe integer range',
            );
        }

        return ++this._nextRevision;
    }

    private isValidRevision(revision: number | undefined): revision is number {
        return revision !== undefined && Number.isSafeInteger(revision) && revision > 0;
    }

    private sendUnsubscribe(queryId: string, subscription: ActiveSubscription): void {
        if (!this._connectionId) return;

        const body: {
            connectionId: string;
            queryId: string;
            revision?: number;
        } = {
            connectionId: this._connectionId,
            queryId,
        };
        if (this._supportsSubscriptionRevisions) {
            body.revision = subscription.revision;
        }

        fetch(this._unsubscribeUrl, {
            method: 'POST',
            headers: (subscription.getHeaders ?? this._getHeaders)(),
            body: JSON.stringify(body),
        }).catch((error) => {
            console.error('SSE hub: unsubscribe POST failed', queryId, error);
        });
    }
}
