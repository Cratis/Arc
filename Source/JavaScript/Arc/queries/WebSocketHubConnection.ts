// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../Globals.js';
import { UnavailableRetry } from './UnavailableRetry.js';
import type { DataReceived } from './ObservableQueryConnection.js';
import { HubConnectionKeepAlive } from './HubConnectionKeepAlive.js';
import type { IReconnectPolicy } from './IReconnectPolicy.js';
import { ReconnectPolicy } from './ReconnectPolicy.js';
import { QueryResult } from './QueryResult.js';
import { AbandonedConnection } from './AbandonedConnection.js';
import { ConnectionProof } from './ConnectionProof.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/**
 * Message types matching the backend {@link ObservableQueryHubMessageType} enum.
 * Serialized as strings by the JsonStringEnumConverter on the server.
 */
export enum HubMessageType {
    Subscribe = 'Subscribe',
    Unsubscribe = 'Unsubscribe',
    QueryResult = 'QueryResult',
    Unauthorized = 'Unauthorized',
    Error = 'Error',
    Ping = 'Ping',
    Pong = 'Pong',
    Connected = 'Connected',
    Unavailable = 'Unavailable',
}

/**
 * Wire format for messages exchanged over the observable query WebSocket and SSE hub transports.
 */
export interface HubMessage {
    type: HubMessageType;
    queryId?: string;

    /** Optional positive safe-integer revision used to reject stale replacement messages. */
    revision?: number;

    /**
     * Whether the server supports revision-aware subscription operations and result frames.
     * Only present on {@link HubMessageType.Connected} messages from capable servers.
     */
    supportsSubscriptionRevisions?: boolean;

    /** Whether the server negotiated unavailable notifications for revisioned subscriptions. */
    supportsUnavailable?: boolean;
    payload?: any;
    timestamp?: number;

    /**
     * The server's keep-alive interval in milliseconds, or 0 when keep-alive is disabled.
     * Only present on {@link HubMessageType.Connected} messages.
     */
    keepAliveIntervalMs?: number;
}

/**
 * Matches the backend {@link ObservableQuerySubscriptionRequest} record.
 */
export interface SubscriptionRequest {
    queryName: string;
    arguments?: Record<string, string | null>;
    page?: number;
    pageSize?: number;
    sortBy?: string;
    sortDirection?: string;
    transferMode?: string;
}

interface ActiveSubscription {
    request: SubscriptionRequest;
    callback: DataReceived<any>;
    revision: number;
    readonly unavailableRetry: UnavailableRetry;
}

/**
 * Represents a single multiplexed WebSocket connection to the observable query hub
 * at {@code /.cratis/queries/ws}.
 *
 * Multiple query subscriptions are carried over the same physical WebSocket. Each subscription
 * is identified by a client-generated {@code queryId}; the server tags every result message with
 * the same id so responses can be routed to the correct callback. The client initially subscribes
 * without revisions for compatibility with older servers, then replaces active subscriptions with
 * revision-aware operations when the server advertises support in a Connected message.
 */
export class WebSocketHubConnection {
    /** How long to wait for the server's Connected message before subscribing the way older servers expect. */
    static readonly ConnectedGraceMs = 1000;

    private _socket?: WebSocket;
    private _disconnected = false;
    private _subscriptions: Map<string, ActiveSubscription> = new Map();
    private readonly _keepAlive: HubConnectionKeepAlive;
    private _lastPingSentTime?: number;
    private _lastPongLatency: number = 0;
    private _latencySamples: number[] = [];
    private _nextRevision = 0;
    private _supportsSubscriptionRevisions = false;
    private _supportsUnavailable = false;
    private _reconnectPending = false;
    private _subscriptionsReleased = false;
    private _releaseTimer?: ReturnType<typeof setTimeout>;
    private readonly _proof: ConnectionProof;
    private readonly _abandoned = new AbandonedConnection(() => this.ensureConnected());

    /**
     * Initializes a new instance of {@link WebSocketHubConnection}.
     * @param {string} _url The WebSocket URL of the hub endpoint (e.g. {@code ws://localhost:5000/.cratis/queries/ws}).
     * @param {string} _microservice The microservice name to pass as a query argument.
     * @param {number} pingIntervalMs How often to send keep-alive pings when the connection is idle (default: 10 000 ms).
     * @param {IReconnectPolicy} _policy The reconnect policy to use (default: {@link ReconnectPolicy}).
     */
    constructor(
        private readonly _url: string,
        private readonly _microservice: string,
        pingIntervalMs: number = 10000,
        private readonly _policy: IReconnectPolicy = new ReconnectPolicy(),
    ) {
        this._proof = new ConnectionProof(_policy);
        this._keepAlive = new HubConnectionKeepAlive(pingIntervalMs, () => {
            if (this._socket?.readyState === WebSocket.OPEN) {
                this._lastPingSentTime = Date.now();
                this.sendMessage({
                    type: HubMessageType.Ping,
                    timestamp: this._lastPingSentTime,
                });
            }
        });
    }

    /**
     * Gets the number of active query subscriptions on this connection.
     */
    get queryCount(): number {
        return this._subscriptions.size;
    }

    /**
     * Gets whether the WebSocket connection is currently open.
     */
    get isConnected(): boolean {
        return this._socket?.readyState === WebSocket.OPEN;
    }

    /**
     * Gets the latency of the last ping/pong sequence in milliseconds.
     */
    get lastPingLatency(): number {
        return this._lastPongLatency;
    }

    /**
     * Gets the rolling average latency in milliseconds.
     */
    get averageLatency(): number {
        if (this._latencySamples.length === 0) return 0;
        return (
            this._latencySamples.reduce((a, b) => a + b, 0) / this._latencySamples.length
        );
    }

    /**
     * Subscribe to a query on this hub connection.
     * If the WebSocket is not yet open, the subscribe message will be sent once the connection is established.
     * @param {string} queryId Client-generated unique identifier for this subscription.
     * @param {SubscriptionRequest} request The subscription request payload.
     * @param {DataReceived<any>} callback Callback invoked whenever the server pushes a result for this query.
     */
    subscribe(
        queryId: string,
        request: SubscriptionRequest,
        callback: DataReceived<any>,
    ): void {
        this._subscriptions.get(queryId)?.unavailableRetry.cancel();
        const subscription = { request, callback, revision: this.getNextRevision(), unavailableRetry: new UnavailableRetry() };
        this._subscriptions.set(queryId, subscription);
        this.ensureConnected();

        if (this.isOpenAndReleased()) {
            this.sendSubscribeMessage(queryId, subscription);
        }
        // Until the server has said what it supports, subscriptions are held back and sent once, by releaseSubscriptions.
    }

    /**
     * Unsubscribe from a query on this hub connection.
     * @param {string} queryId The identifier of the subscription to cancel.
     */
    unsubscribe(queryId: string): void {
        const subscription = this._subscriptions.get(queryId);
        subscription?.unavailableRetry.cancel();
        this._subscriptions.delete(queryId);

        if (this.isOpenAndReleased() && subscription) {
            const message: HubMessage = {
                type: HubMessageType.Unsubscribe,
                queryId,
            };
            if (this._supportsSubscriptionRevisions) {
                message.revision = subscription.revision;
            }
            this.sendMessage(message);
        }

        // If no subscriptions remain, close the connection to free resources.
        if (this._subscriptions.size === 0) {
            this.close();
        }
    }

    /**
     * Permanently close this hub connection and clean up all subscriptions.
     */
    dispose(): void {
        for (const subscription of this._subscriptions.values()) subscription.unavailableRetry.cancel();
        this._subscriptions.clear();
        this.close();
    }

    private ensureConnected(): void {
        if (this._disconnected) {
            // Reset disconnected flag when a new subscription comes in
            this._disconnected = false;
        }

        if (this.isSocketLive(this._socket)) {
            this.cancelPendingReconnect();
            return;
        }

        // A subscription can arrive while an earlier close is waiting in reconnect backoff. The immediate open owns
        // the connection now, so the delayed callback must not be allowed to create a competing socket later.
        this.cancelPendingReconnect();
        if (this._abandoned.clear()) this._policy.reset();
        this.openSocket();
    }

    private close(): void {
        this._disconnected = true;
        this._keepAlive.stop();
        this._policy.cancel();
        // The next subscriber starts afresh, and does not inherit the attempts made for the ones that left.
        this._abandoned.clear();
        this._policy.reset();
        this._reconnectPending = false;
        this.resetSubscriptionRelease();
        const socket = this._socket;
        this._socket = undefined;
        this._supportsSubscriptionRevisions = false;
        this._supportsUnavailable = false;
        if (socket) {
            this.detachAndCloseSocket(socket);
        }
    }

    private openSocket(): void {
        const currentSocket = this._socket;
        if (this.isSocketLive(currentSocket)) {
            return;
        }

        if (currentSocket) {
            this._socket = undefined;
            this.detachAndCloseSocket(currentSocket);
        }

        this._supportsSubscriptionRevisions = false;
        this._supportsUnavailable = false;
        this.resetSubscriptionRelease();

        const url = this.buildSocketUrl();
        const socket = new WebSocket(url);
        this._socket = socket;

        socket.onopen = () => {
            if (!this.isActiveSocket(socket)) return;
            this.handleSocketOpened(socket, url);
        };

        socket.onclose = () => {
            if (!this.isActiveSocket(socket)) return;
            this.handleSocketClosed(url);
        };

        socket.onerror = (error) => {
            if (!this.isActiveSocket(socket)) return;
            console.error('Hub connection error', url, error);
            this._keepAlive.stop();
            // onclose will fire after onerror, triggering reconnect
        };

        socket.onmessage = (ev) => {
            if (!this.isActiveSocket(socket)) return;
            this.handleMessage(ev.data as string);
        };
    }

    private buildSocketUrl(): string {
        let url = this._url + (this._url.includes('?') ? '&' : '?') + 'supportsUnavailable=true';
        if (this._microservice?.length > 0) {
            const param = `${Globals.microserviceWSQueryArgument}=${encodeURIComponent(this._microservice)}`;
            url += (url.includes('?') ? '&' : '?') + param;
        }
        return url;
    }

    private isSocketLive(socket: WebSocket | undefined): boolean {
        return (
            socket !== undefined &&
            (socket.readyState === WebSocket.OPEN || socket.readyState === WebSocket.CONNECTING)
        );
    }

    private isActiveSocket(socket: WebSocket): boolean {
        return this._socket === socket && !this._disconnected;
    }

    private isOpenAndReleased(): boolean {
        return this._socket?.readyState === WebSocket.OPEN && this._subscriptionsReleased;
    }

    private handleSocketOpened(socket: WebSocket, url: string): void {
        console.log('Hub connection established', url);
        this.cancelPendingReconnect();
        this._proof.begin();
        this._keepAlive.start();

        // A capable server announces itself with a Connected message straight after accepting the socket. Sending
        // the subscriptions before that would mean sending them twice (once without a revision, once with), and the
        // server would run every query twice and cancel the first run. Wait for it, and only fall back to the
        // revision-less form for a server that never says anything.
        this._releaseTimer = setTimeout(() => {
            this._releaseTimer = undefined;
            if (this.isActiveSocket(socket)) {
                this.releaseSubscriptions();
            }
        }, WebSocketHubConnection.ConnectedGraceMs);
    }

    private handleSocketClosed(url: string): void {
        console.log('Hub connection closed', url);
        this._proof.end();
        this._socket = undefined;
        this._supportsSubscriptionRevisions = false;
        this._supportsUnavailable = false;
        this.resetSubscriptionRelease();
        this._keepAlive.stop();
        if (this._subscriptions.size === 0) return;
        this._reconnectPending = true;
        const scheduled = this._policy.schedule(() => {
            this._reconnectPending = false;
            if (!this._disconnected && this._subscriptions.size > 0) {
                this.ensureConnected();
            }
        }, this._url);
        if (!scheduled) {
            this._reconnectPending = false;
            this._abandoned.abandon(this._subscriptions);
        }
    }

    private cancelPendingReconnect(): void {
        if (!this._reconnectPending) return;

        this._policy.cancel();
        this._reconnectPending = false;
    }

    private detachAndCloseSocket(socket: WebSocket): void {
        this._proof.end();
        socket.onopen = null;
        socket.onclose = null;
        socket.onerror = null;
        socket.onmessage = null;
        socket.close();
    }

    private resetSubscriptionRelease(): void {
        this._subscriptionsReleased = false;
        if (this._releaseTimer !== undefined) {
            clearTimeout(this._releaseTimer);
            this._releaseTimer = undefined;
        }
    }

    private releaseSubscriptions(): void {
        if (this._subscriptionsReleased) return;
        this._subscriptionsReleased = true;
        if (this._releaseTimer !== undefined) {
            clearTimeout(this._releaseTimer);
            this._releaseTimer = undefined;
        }
        this.sendAllSubscriptions();
    }

    private sendAllSubscriptions(): void {
        for (const [queryId, sub] of this._subscriptions) {
            this.sendSubscribeMessage(queryId, sub);
        }
    }

    private sendSubscribeMessage(
        queryId: string,
        subscription: ActiveSubscription,
    ): void {
        if (subscription.unavailableRetry.pending) return;
        const message: HubMessage = {
            type: HubMessageType.Subscribe,
            queryId,
            payload: subscription.request,
        };
        if (this._supportsSubscriptionRevisions) {
            message.revision = subscription.revision;
        }
        this.sendMessage(message);
    }

    private sendMessage(message: HubMessage): void {
        if (this._socket?.readyState === WebSocket.OPEN) {
            this._socket.send(JSON.stringify(message));
        }
    }

    private handleMessage(rawData: string): void {
        try {
            const message = JSON.parse(rawData) as HubMessage;

            // Every received message is activity — skip keep-alive ping if data is flowing.
            this._keepAlive.recordActivity();

            switch (message.type) {
                case HubMessageType.Connected:
                    this.handleConnected(message);
                    break;
                case HubMessageType.QueryResult:
                    this.handleQueryResult(message);
                    break;
                case HubMessageType.Pong:
                    this.handlePong(message);
                    break;
                case HubMessageType.Unavailable:
                    this.handleUnavailable(message);
                    break;
                case HubMessageType.Unauthorized:
                    console.warn('Hub: query unauthorized', message.queryId);
                    this.handleUnauthorized(message);
                    break;
                case HubMessageType.Error:
                    this.handleError(message);
                    break;
            }
        } catch (error) {
            console.error('Hub: error parsing message', error);
        }
    }

    private handleConnected(message: HubMessage): void {
        this._supportsUnavailable = message.supportsUnavailable === true;
        if (this._subscriptionsReleased) return;

        // Capability is known before anything is sent, so every subscription goes out exactly once, in its final form.
        this._supportsSubscriptionRevisions = message.supportsSubscriptionRevisions === true;
        this.releaseSubscriptions();
    }

    private handleQueryResult(message: HubMessage): void {
        if (!message.queryId) return;

        const sub = this._subscriptions.get(message.queryId);
        if (!sub || !this.isMessageForCurrentSubscription(message)) return;

        const result = message.payload as QueryResult<any>;
        if (!sub.unavailableRetry.accepts(result)) return;
        if (result?.isValid === false) this._subscriptions.delete(message.queryId);
        this._proof.consider(result);
        sub.callback(result);
    }

    private handleError(message: HubMessage): void {
        if (!this.isMessageForCurrentSubscription(message)) return;
        console.error('Hub: query error', message.queryId, message.payload);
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
        this.handleQueryResult({ ...message, payload: result });
    }

    private handleUnauthorized(message: HubMessage): void {
        if (!message.queryId) return;

        const sub = this._subscriptions.get(message.queryId);
        if (!sub || !this.isMessageForCurrentSubscription(message)) return;

        sub.unavailableRetry.cancel();
        this._subscriptions.delete(message.queryId);
        sub.callback(QueryResult.unauthorized());
    }

    private handleUnavailable(message: HubMessage): void {
        if (!this._supportsUnavailable || !this._supportsSubscriptionRevisions) return;
        if (!this.isMessageForCurrentSubscription(message)) return;

        const queryId = message.queryId!;
        const subscription = this._subscriptions.get(queryId)!;
        subscription.unavailableRetry.schedule(() => {
            subscription.revision = this.getNextRevision();
            if (this.isOpenAndReleased()) this.sendSubscribeMessage(queryId, subscription);
        });
    }

    private isMessageForCurrentSubscription(message: HubMessage): boolean {
        if (!message.queryId) return false;

        if (!this._supportsSubscriptionRevisions) {
            return (
                message.revision === undefined &&
                this._subscriptions.has(message.queryId)
            );
        }

        return (
            this.isValidRevision(message.revision) &&
            this._subscriptions.get(message.queryId)?.revision === message.revision
        );
    }

    private isValidRevision(revision: number | undefined): revision is number {
        return revision !== undefined && Number.isSafeInteger(revision) && revision > 0;
    }

    private getNextRevision(): number {
        if (this._nextRevision >= Number.MAX_SAFE_INTEGER) {
            throw new RangeError(
                'WebSocket hub subscription revision exhausted the safe integer range',
            );
        }

        return ++this._nextRevision;
    }

    private handlePong(message: HubMessage): void {
        if (message.timestamp && this._lastPingSentTime) {
            const latency = Date.now() - message.timestamp;
            this._lastPongLatency = latency;
            this._latencySamples.push(latency);

            if (this._latencySamples.length > 100) {
                this._latencySamples.shift();
            }
        }
    }
}
