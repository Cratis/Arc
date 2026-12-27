// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../Globals.js';
import type { ObservableQueryRequestOptions } from '../RequestDefaults.js';
import { AbandonedConnection } from './AbandonedConnection.js';
import { ConnectionProof } from './ConnectionProof.js';
import { IObservableQueryConnection } from './IObservableQueryConnection.js';
import { IReconnectPolicy } from './IReconnectPolicy.js';
import { DataReceived } from './ObservableQueryConnection.js';
import { QueryResult } from './QueryResult.js';
import { PageCacheSuspension } from './PageCacheSuspension.js';
import { ReconnectPolicy } from './ReconnectPolicy.js';

/**
 * The SSE demultiplexer route used when connecting through the multiplexed observable query endpoint.
 */
export const SSE_HUB_ROUTE = '/.cratis/queries/sse';

/** The `EventSource.CLOSED` ready state, which is not available as a constant where `EventSource` is not defined. */
const CLOSED = 2;

/**
 * Represents a direct Server-Sent Events (SSE) connection for a single observable query.
 *
 * In direct mode the URL points to the per-query endpoint (e.g. `/api/queries/latest`).
 * The backend detects the `Accept: text/event-stream` header and streams results directly.
 *
 * The caller (typically {@link createObservableQueryConnection}) decides which URL to use;
 * this class is transport-agnostic beyond being SSE.
 */
export class ServerSentEventQueryConnection<TDataType> implements IObservableQueryConnection<TDataType> {
    private _eventSource?: EventSource;
    private _disconnected = false;
    private _unauthorized = false;
    private _open?: () => void;
    private readonly _abandoned = new AbandonedConnection(() => this.startOver());
    private readonly _proof: ConnectionProof;
    private readonly _pageCache = new PageCacheSuspension(() => this.closeCurrent(), () => this.startOver());

    /** @inheritdoc */
    readonly lastPingLatency: number = 0;

    /** @inheritdoc */
    readonly averageLatency: number = 0;

    /**
     * Initializes a new instance of {@link ServerSentEventQueryConnection}.
     * @param {URL} url The fully qualified URL of the SSE endpoint (including query parameters).
     * @param {ObservableQueryRequestOptions} _options Optional request options scoped to this client.
     * @param {IReconnectPolicy} _reconnectPolicy The policy for opening a stream again after the browser has given up on it (default: {@link ReconnectPolicy}).
     */
    constructor(
        private readonly _url: URL,
        private readonly _options?: ObservableQueryRequestOptions,
        private readonly _reconnectPolicy: IReconnectPolicy = new ReconnectPolicy(),
    ) {
        this._proof = new ConnectionProof(_reconnectPolicy);
    }

    /** @inheritdoc */
    connect(dataReceived: DataReceived<TDataType>, queryArguments?: object): void {
        if (this._disconnected || this._unauthorized) return;

        // Guard against environments where EventSource is not available (e.g. Node.js, SSR)
        // and no custom factory has been supplied to substitute it.
        const createEventSource = (this._options ?? Globals).eventSourceFactory;
        if (!createEventSource && typeof EventSource === 'undefined') {
            return;
        }

        let url = this._url.toString();
        if (queryArguments) {
            const separator = url.includes('?') ? '&' : '?';
            const query = Object.entries(queryArguments)
                .filter(([, value]) => value !== undefined && value !== null)
                .map(([key, value]) => `${encodeURIComponent(key)}=${encodeURIComponent(String(value))}`)
                .join('&');
            if (query) {
                url = `${url}${separator}${query}`;
            }
        }

        this.retireCurrent();
        // Closing the previous stream can run application code that disconnects.
        if (this._disconnected) return;
        this._open = () => {
            const eventSource = createEventSource ? createEventSource(url) : new EventSource(url);
            this._eventSource = eventSource;
            eventSource.onopen = () => {
                if (this._eventSource === eventSource) this._proof.begin();
            };
            eventSource.onmessage = (event: MessageEvent) => {
                if (this._eventSource === eventSource) this.handleMessage(event, url, dataReceived);
            };
            eventSource.onerror = () => this.handleError(eventSource, url, dataReceived);
        };
        this._pageCache.start();
        if (!this._pageCache.isSuspended) this._open();
    }

    /** @inheritdoc */
    disconnect(): void {
        if (this._disconnected) return;
        this._disconnected = true;
        this._pageCache.stop();
        this.retireCurrent();
    }

    /** Connecting again replaces the current stream and any attempt to recover it. */
    private retireCurrent(): void {
        this._abandoned.clear();
        this.closeCurrent();
    }

    /** Closes the stream and drops any scheduled attempt to open it again. */
    private closeCurrent(): void {
        this._proof.end();
        this._reconnectPolicy.cancel();
        const eventSource = this._eventSource;
        this._eventSource = undefined;
        eventSource?.close();
    }

    private startOver(): void {
        if (this._pageCache.isSuspended) return;
        this._abandoned.clear();
        this._reconnectPolicy.reset();
        this._open?.();
    }

    /**
     * Handles an error on the stream.
     *
     * The browser retries a network error by itself. It closes the stream for good when the response is an HTTP error
     * or not an event stream, for example a 502 from a proxy, and then only this client can open it again.
     *
     * The browser's own retry has a fixed delay and no limit. When the stream opened but never proved useful, the
     * server is most likely failing the query each time, so this client takes over and backs off.
     * @param {EventSource} eventSource The event source that failed.
     * @param {string} url The stream url.
     * @param {DataReceived<TDataType>} dataReceived Callback that receives the failed result when giving up.
     */
    private handleError(eventSource: EventSource, url: string, dataReceived: DataReceived<TDataType>): void {
        if (this._unauthorized || this._eventSource !== eventSource) return;
        const openedInVain = this._proof.end();
        if (eventSource.readyState !== CLOSED && !openedInVain) {
            console.warn(`SSE: connection error for '${url}', EventSource will retry automatically.`);
            return;
        }

        console.warn(`SSE: stream for '${url}' was lost`);
        this._eventSource = undefined;
        eventSource.close();
        // Closing the stream can run application code that disconnects or connects again.
        if (this._disconnected || this._eventSource || this._pageCache.isSuspended) return;
        if (!this._reconnectPolicy.schedule(() => this._open?.(), url)) {
            this._abandoned.abandon(new Map([[url, { callback: dataReceived }]]));
        }
    }

    private handleMessage(event: MessageEvent, url: string, dataReceived: DataReceived<TDataType>): void {
        if (this._disconnected) return;
        try {
            const result = JSON.parse(event.data as string) as QueryResult<TDataType>;
            if ((result as unknown as { isAuthorized?: boolean })?.isAuthorized === false) {
                this.handleUnauthorized(url, result, dataReceived);
                return;
            }
            if (result?.isValid === false) {
                this.disconnect();
            }
            this._proof.consider(result);
            dataReceived(result);
        } catch (error) {
            console.error('SSE: error parsing message', error);
        }
    }

    /**
     * Handles the terminal result the server sends when the caller is no longer authorized for the query it is
     * subscribed to.
     *
     * Unlike a WebSocket, an `EventSource` re-establishes a stream the server ended - the server closing its response
     * is precisely the signal the browser retries on, roughly every three seconds. Each retry re-runs the whole query
     * pipeline server side just to be denied again, so the stream is only actually terminal if this client closes it.
     * @param {string} url The stream url, for diagnostics.
     * @param {QueryResult<TDataType>} result The unauthorized result to deliver.
     * @param {DataReceived<TDataType>} dataReceived Callback that receives the result.
     */
    private handleUnauthorized(url: string, result: QueryResult<TDataType>, dataReceived: DataReceived<TDataType>): void {
        console.warn(`SSE: stream for '${url}' was ended by the server - no longer authorized`);
        this._unauthorized = true;
        this._proof.end();
        this._pageCache.stop();
        this._reconnectPolicy.cancel();
        this._eventSource?.close();
        dataReceived(result);
    }
}
