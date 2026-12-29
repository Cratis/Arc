// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { ServerSentEventHubConnection } from '../../ServerSentEventHubConnection.js';
import { IReconnectPolicy, ReconnectCallback } from '../../IReconnectPolicy.js';
import type { ObservableQueryRequestOptions } from '../../../RequestDefaults.js';

/* eslint-disable @typescript-eslint/no-explicit-any */

/**
 * Options for a stream per subscription opened through the fake EventSource. A factory can only open a GET, so the
 * subscription travels in its URL instead of a POST body.
 * @returns {ObservableQueryRequestOptions} The options.
 */
export const singleRequestThroughEventSource = (): ObservableQueryRequestOptions => ({
    querySingleRequestSubscribe: true,
    eventSourceFactory: (url: string) => new (globalThis as any).EventSource(url),
} as ObservableQueryRequestOptions);

export class a_server_sent_event_hub_connection {
    connection!: ServerSentEventHubConnection;
    fakeEventSource!: {
        onopen: (() => void) | null;
        onmessage: ((event: MessageEvent) => void) | null;
        onerror: (() => void) | null;
        close: sinon.SinonStub;
        readyState: number;
    };
    eventSources!: Array<typeof this.fakeEventSource>;
    policy!: sinon.SinonStubbedInstance<IReconnectPolicy>;
    fetchStub!: sinon.SinonStub;

    constructor() {
        this.setup();
    }

    /**
     * Re-initializes stubs and creates a fresh {@link ServerSentEventHubConnection}.
     * Call this at the start of each {@code beforeEach} to prevent stub-call
     * accumulation across tests sharing the same context instance.
     */
    setup(): void {
        this.eventSources = [];
        this.fakeEventSource = {
            onopen: null,
            onmessage: null,
            onerror: null,
            close: sinon.stub(),
            readyState: 0,
        };

        // eslint-disable-next-line @typescript-eslint/no-this-alias
        const self = this;
        const FakeEventSourceClass = function (this: any) {
            const eventSource = {
                onopen: null,
                onmessage: null,
                onerror: null,
                close: sinon.stub(),
                readyState: 0, // CONNECTING
            };
            self.eventSources.push(eventSource);
            self.fakeEventSource = eventSource;
            return eventSource;
        };
        (globalThis as any)['EventSource'] = FakeEventSourceClass;
        (globalThis as any)['EventSource'].CONNECTING = 0;
        (globalThis as any)['EventSource'].OPEN = 1;
        (globalThis as any)['EventSource'].CLOSED = 2;

        this.fetchStub = sinon.stub().resolves({ ok: true });
        (globalThis as any)['fetch'] = this.fetchStub;

        this.policy = {
            attempt: 0,
            schedule: sinon.stub<[ReconnectCallback, string], boolean>().returns(true),
            reset: sinon.stub(),
            cancel: sinon.stub(),
        };

        this.connection = new ServerSentEventHubConnection(
            'http://localhost/.cratis/queries/sse',
            'http://localhost/.cratis/queries/sse/subscribe',
            'http://localhost/.cratis/queries/sse/unsubscribe',
            '',
            undefined,
            undefined,
            this.policy,
        );
    }

    simulateOpen(): void {
        this.fakeEventSource.readyState = 1; // OPEN
        this.fakeEventSource.onopen?.();
    }

    simulateMessage(payload: Record<string, unknown>): void {
        this.fakeEventSource.onmessage?.({
            data: JSON.stringify(payload),
        } as MessageEvent);
    }

    simulateError(): void {
        this.fakeEventSource.onerror?.();
    }
}
