// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../Globals.js';
import { AbandonedConnection } from './AbandonedConnection.js';
import { ConnectionProof } from './ConnectionProof.js';
import { IObservableQueryConnection } from './IObservableQueryConnection.js';
import { IReconnectPolicy } from './IReconnectPolicy.js';
import { ReconnectPolicy } from './ReconnectPolicy.js';
import { QueryResult } from './QueryResult.js';
import { WebSocketMessage, WebSocketMessageType } from './WebSocketMessage.js';

export type DataReceived<TDataType> = (data: QueryResult<TDataType>) => void;

/**
 * Represents the connection for an observable query.
 */
export class ObservableQueryConnection<TDataType> implements IObservableQueryConnection<TDataType> {

    private _socket!: WebSocket;
    private _disconnected = false;
    private _unauthorized = false;
    private _url: string;
    private _pingInterval?: ReturnType<typeof setInterval>;
    private _pingIntervalMs: number = 10000;
    private _lastPingSentTime?: number;
    private _lastPongLatency: number = 0;
    private _latencySamples: number[] = [];
    private _connectionStartTime?: number;
    private _open?: () => void;
    private readonly _abandoned = new AbandonedConnection(() => this.startOver());
    private readonly _proof: ConnectionProof;

    /**
     * Initializes a new instance of the {@link ObservableQueryConnection<TDataType>} class.
     * @param {Url} url The fully qualified Url.
     * @param {string} _microservice The microservice name.
     * @param {number} pingIntervalMs The ping interval in milliseconds (default: 10000).
     * @param {IReconnectPolicy} reconnectPolicy The reconnect policy to use (default: {@link ReconnectPolicy}).
     */
    constructor(url: URL, private readonly _microservice: string, pingIntervalMs: number = 10000, private readonly _reconnectPolicy: IReconnectPolicy = new ReconnectPolicy()) {
        this._pingIntervalMs = pingIntervalMs;
        this._proof = new ConnectionProof(_reconnectPolicy);
        const secure = url.protocol?.indexOf('https') === 0 || false;

        this._url = `${secure ? 'wss' : 'ws'}://${url.host}${url.pathname}${url.search}`;
        if (this._microservice?.length > 0) {
            const microserviceParam = `${Globals.microserviceWSQueryArgument}=${this._microservice}`;
            if (this._url.indexOf('?') > 0) {
                this._url = `${this._url}&${microserviceParam}`;
            } else {
                this._url = `${this._url}?${microserviceParam}`;
            }
        }
    }

    /**
     * Disposes the connection.
     */
    dispose() {
        this.disconnect();
    }

    /**
     * Gets the latency of the last ping/pong sequence in milliseconds.
     */
    get lastPingLatency(): number {
        return this._lastPongLatency;
    }

    /**
     * Gets the average latency since the connection started in milliseconds.
     */
    get averageLatency(): number {
        if (this._latencySamples.length === 0) {
            return 0;
        }
        const sum = this._latencySamples.reduce((acc, val) => acc + val, 0);
        return sum / this._latencySamples.length;
    }

    /** @inheritdoc */
    connect(dataReceived: DataReceived<TDataType>, queryArguments?: object) {
        let url = this._url;
        if (queryArguments) {
            if (url.indexOf('?') < 0) {
                url = `${url}?`;
            } else {
                url = `${url}&`;
            }
            const query = Object.keys(queryArguments).map(key => `${key}=${queryArguments[key]}`).join('&');
            url = `${url}${query}`;
        }

        const connectSocket = () => {
            const socket = new WebSocket(url);
            this._socket = socket;
            let isLost = false;
            const isActive = () => this._socket === socket && !isLost;

            // A socket that fails raises both an error and a close. Together they are one lost connection.
            const reconnect = () => {
                isLost = true;
                this._proof.end();
                this.stopPinging();
                if (!this._reconnectPolicy.schedule(connectSocket, url)) {
                    this._abandoned.abandon(new Map([[url, { callback: dataReceived }]]));
                }
            };

            socket.onopen = () => {
                if (this._disconnected || !isActive()) return;
                console.log(`Connection for '${url}' established`);
                this._proof.begin();
                this._connectionStartTime = Date.now();
                this.startPinging();
            };
            socket.onclose = () => {
                if (this._disconnected || this._unauthorized || !isActive()) return;
                console.log(`Unexpected connection closed for route '${url}'`);
                reconnect();
            };
            socket.onerror = (error) => {
                if (this._disconnected || this._unauthorized || !isActive()) return;
                console.log(`Error with connection for '${url}' - ${error}`);
                reconnect();
            };
            socket.onmessage = (ev) => {
                if (this._disconnected) {
                    console.log('Received message after closing connection');
                    return;
                }
                if (!isActive()) return;
                this.handleMessage(ev.data, dataReceived);
            };
        };

        if (this._disconnected || this._unauthorized) return;
        this.retireCurrent();
        // Closing the previous socket can run application code that disconnects.
        if (this._disconnected) return;
        this._open = connectSocket;
        connectSocket();
    }

    /** @inheritdoc */
    disconnect() {
        if (this._disconnected) {
            return;
        }
        console.log(`Disconnecting '${this._url}'`);
        this._disconnected = true;
        this._abandoned.clear();
        this._proof.end();
        this._reconnectPolicy.cancel();
        this.stopPinging();
        this._socket?.close();
        console.log(`Connection for '${this._url}' closed`);
        this._socket = undefined!;
    }

    /** Connecting again replaces the current socket and any attempt to recover it. */
    private retireCurrent() {
        this._abandoned.clear();
        this._proof.end();
        this._reconnectPolicy.cancel();
        this.stopPinging();
        const socket = this._socket;
        this._socket = undefined!;
        socket?.close();
    }

    private startOver() {
        this._abandoned.clear();
        this._reconnectPolicy.reset();
        this._open?.();
    }

    private startPinging() {
        this.stopPinging();
        this._pingInterval = setInterval(() => {
            this.sendPing();
        }, this._pingIntervalMs);
    }

    private stopPinging() {
        if (this._pingInterval) {
            clearInterval(this._pingInterval);
            this._pingInterval = undefined;
        }
    }

    private sendPing() {
        if (this._disconnected || !this._socket || this._socket.readyState !== WebSocket.OPEN) {
            return;
        }

        this._lastPingSentTime = Date.now();
        const pingMessage: WebSocketMessage = {
            type: WebSocketMessageType.Ping,
            timestamp: this._lastPingSentTime
        };

        this._socket.send(JSON.stringify(pingMessage));
    }

    private handleMessage(rawData: string, dataReceived: DataReceived<TDataType>) {
        try {
            const message = JSON.parse(rawData) as WebSocketMessage;

            // Handle messages based on type
            if (message.type === WebSocketMessageType.Pong) {
                this.handlePong(message);
            } else if (message.type === WebSocketMessageType.Data || !message.type) {
                // For new-style messages (type === 'Data') the query result is wrapped in message.data.
                // For legacy/backward-compatible messages (no type) the entire message IS the query result.
                const data = message.type === WebSocketMessageType.Data ? message.data : message;
                this.handleResult(data as QueryResult<TDataType>, dataReceived);
            }
        } catch (error) {
            console.error('Error parsing WebSocket message:', error);
        }
    }

    private handleResult(result: QueryResult<TDataType>, dataReceived: DataReceived<TDataType>) {
        if (result?.isAuthorized === false) {
            this.handleUnauthorized(result, dataReceived);
            return;
        }

        if (result?.isValid === false) {
            this.disconnect();
        }
        this._proof.consider(result);
        dataReceived(result);
    }

    /**
     * Handles the terminal result the server sends when the caller is no longer authorized for the query it is
     * subscribed to. The subscription is over for good, so the result is delivered and the automatic reconnect is
     * suppressed — reconnecting would re-subscribe, be denied again, and loop.
     * @param {QueryResult<TDataType>} result The unauthorized result to deliver.
     * @param {DataReceived<TDataType>} dataReceived Callback that receives the result.
     */
    private handleUnauthorized(result: QueryResult<TDataType>, dataReceived: DataReceived<TDataType>) {
        console.warn(`Connection for '${this._url}' was ended by the server - no longer authorized`);
        this._unauthorized = true;
        this._proof.end();
        this.stopPinging();
        this._reconnectPolicy.cancel();
        dataReceived(result);
        this._socket?.close();
    }

    private handlePong(message: WebSocketMessage) {
        if (message.timestamp && this._lastPingSentTime) {
            const latency = Date.now() - message.timestamp;
            this._lastPongLatency = latency;
            this._latencySamples.push(latency);

            // Keep only the last 100 samples for average calculation
            if (this._latencySamples.length > 100) {
                this._latencySamples.shift();
            }
        }
    }
}
