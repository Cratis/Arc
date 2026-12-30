// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { ServerSentEventStreamHub, forgetUnsupportedStreamServers, type StreamSource } from '../../ServerSentEventStreamHub.js';
import type { IObservableQueryHubConnection } from '../../IObservableQueryHubConnection.js';
import type { IReconnectPolicy, ReconnectCallback } from '../../IReconnectPolicy.js';
import { HubMessageType } from '../../WebSocketHubConnection.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

export const url = 'http://localhost/.cratis/queries/sse';
export const gatherMs = 50;

/** A stream the hub opened, and what it was opened with. */
export class OpenedStream implements StreamSource {
    readyState = 0;
    onopen: (() => void) | null = null;
    onmessage: ((data: string) => void) | null = null;
    onerror: ((status: number | undefined) => void) | null = null;
    readonly close = sinon.spy(() => { this.readyState = 2; });

    constructor(readonly url: string, readonly headers: Record<string, string>, readonly body: { subscriptions: { queryId: string; request: any; revision: number }[] }) {}

    get queryIds(): string[] {
        return this.body.subscriptions.map(subscription => subscription.queryId);
    }

    revisionOf(queryId: string): number {
        return this.body.subscriptions.find(subscription => subscription.queryId === queryId)!.revision;
    }

    /** The server answers and says it is connected. */
    connect(keepAliveIntervalMs?: number): void {
        this.readyState = 1;
        this.onopen?.();
        this.send({ type: HubMessageType.Connected, payload: 'connection', supportsUnavailable: true, supportsSubscriptionRevisions: true, keepAliveIntervalMs });
    }

    /** The server sends a result for a query on this stream. */
    result(queryId: string, data: unknown): void {
        this.send({ type: HubMessageType.QueryResult, queryId, revision: this.revisionOf(queryId), payload: { isSuccess: true, isValid: true, data } });
    }

    send(message: object): void {
        this.onmessage?.(JSON.stringify(message));
    }

    /** The stream fails, with the status of the answer when there was one. */
    fail(status?: number): void {
        this.readyState = 2;
        this.onerror?.(status);
    }
}

export class a_stream_hub {
    hub!: ServerSentEventStreamHub;
    streams!: OpenedStream[];
    fallback!: sinon.SinonStubbedInstance<IObservableQueryHubConnection>;
    policy!: sinon.SinonStubbedInstance<IReconnectPolicy>;
    clock!: sinon.SinonFakeTimers;

    setup(): void {
        forgetUnsupportedStreamServers();
        this.clock = sinon.useFakeTimers();
        this.streams = [];
        this.fallback = {
            queryCount: 0,
            isConnected: false,
            lastPingLatency: 0,
            averageLatency: 0,
            subscribe: sinon.stub(),
            unsubscribe: sinon.stub(),
            dispose: sinon.stub(),
        } as any;
        this.policy = {
            attempt: 0,
            schedule: sinon.stub<[ReconnectCallback, string], boolean>().returns(true),
            reset: sinon.stub(),
            cancel: sinon.stub(),
        };
        this.hub = this.createHub();
    }

    createHub(): ServerSentEventStreamHub {
        return new ServerSentEventStreamHub(url, '', () => this.fallback, {
            gatherMs,
            policy: this.policy,
            getHeaders: () => ({ 'Content-Type': 'application/json' }),
            openStream: (streamUrl, headers, body) => {
                const stream = new OpenedStream(streamUrl, headers, JSON.parse(body));
                this.streams.push(stream);
                return stream;
            },
        });
    }

    gather(): void {
        this.clock.tick(gatherMs);
    }

    get latest(): OpenedStream {
        return this.streams[this.streams.length - 1];
    }

    teardown(): void {
        this.hub.dispose();
        this.clock.restore();
        sinon.restore();
    }
}
