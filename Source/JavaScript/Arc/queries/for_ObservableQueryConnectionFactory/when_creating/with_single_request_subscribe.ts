// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { Globals, ObservableQueryTransferMode } from '../../../Globals.js';
import { given } from '../../../given.js';
import { createObservableQueryConnection, type QueryConnectionDescriptor } from '../../ObservableQueryConnectionFactory.js';
import { resetSharedMultiplexer } from '../../ObservableQueryMultiplexer.js';
import { QueryTransportMethod } from '../../QueryTransportMethod.js';
import { HubMessageType, type SubscriptionRequest } from '../../WebSocketHubConnection.js';
import { a_descriptor } from '../given/a_descriptor.js';

class FakeEventSource {
    static readonly CLOSED = 2;
    static readonly OPEN = 1;
    onmessage?: (event: { data: string }) => void;
    onerror?: () => void;
    readyState = FakeEventSource.OPEN;
    readonly close = vi.fn(() => { this.readyState = FakeEventSource.CLOSED; });

    constructor(readonly url: string) { }

    send(message: object): void {
        this.onmessage?.({ data: JSON.stringify(message) });
    }

    connected(connectionId: string, supportsSingleRequestSubscribe?: boolean): void {
        this.send({ type: HubMessageType.Connected, payload: connectionId, keepAliveIntervalMs: 0, supportsSubscriptionRevisions: true, supportsSingleRequestSubscribe });
    }

    get encoded(): string | null {
        return new URL(this.url).searchParams.get('subscribe');
    }

    get body(): { queryId: string; revision: number; request: SubscriptionRequest } {
        const decoded = atob(this.encoded!.replace(/-/g, '+').replace(/_/g, '/'));
        return JSON.parse(new TextDecoder().decode(Uint8Array.from(decoded, char => char.charCodeAt(0))));
    }
}

describe('when creating SSE hub subscriptions with single-request negotiation', given(a_descriptor, context => {
    let sources: FakeEventSource[];
    let descriptor: QueryConnectionDescriptor;
    let restoreGlobals: () => void;
    const fetch = vi.fn<typeof globalThis.fetch>().mockResolvedValue({ ok: true } as Response);

    function subscribe(args?: object) {
        const connection = createObservableQueryConnection(descriptor);
        const onResult = vi.fn();
        connection.connect(onResult, args);
        return { connection, onResult };
    }

    function createSource(url: string): FakeEventSource {
        const source = new FakeEventSource(url);
        sources.push(source);
        return source;
    }

    beforeEach(() => {
        sources = [];
        const { querySingleRequestSubscribe, eventSourceFactory, queryConnectionCount } = Globals;
        restoreGlobals = () => Object.assign(Globals, {
            querySingleRequestSubscribe, eventSourceFactory, queryConnectionCount,
            queryDirectMode: context.originalDirectMode, queryTransportMethod: context.originalTransportMethod,
        });
        Globals.queryTransportMethod = QueryTransportMethod.ServerSentEvents;
        Globals.queryDirectMode = false;
        Globals.querySingleRequestSubscribe = true;
        Globals.queryConnectionCount = 1;
        Globals.eventSourceFactory = undefined;
        descriptor = { ...context.descriptor };
        fetch.mockClear();
        vi.stubGlobal('fetch', fetch);
        vi.stubGlobal('EventSource', Object.assign(function (url: string) { return createSource(url); }, FakeEventSource));
    });

    afterEach(() => {
        resetSharedMultiplexer();
        restoreGlobals();
        vi.unstubAllGlobals();
        vi.useRealTimers();
    });

    it('should use one stream per subscription without control POSTs when the server advertises support', () => {
        const first = subscribe({ name: 'Åse', page: 2, pageSize: 10, sortBy: 'name', sortDirection: 'asc' });
        const second = subscribe({ name: 'Bob' });
        expect(sources).toHaveLength(2);
        expect(sources[0].body.request).toEqual({
            queryName: descriptor.queryName, arguments: { name: 'Åse' }, page: 2, pageSize: 10,
            sortBy: 'name', sortDirection: 'asc', transferMode: Globals.observableQueryTransferMode,
        });
        expect(sources[0].body).not.toHaveProperty('connectionId');

        sources[0].connected('first', true);
        sources[1].connected('second', true);
        const { queryId, revision } = sources[1].body;
        sources[1].send({ type: HubMessageType.QueryResult, queryId, revision, payload: { data: ['Bob'] } });
        expect(first.onResult).not.toHaveBeenCalled();
        expect(second.onResult).toHaveBeenCalledWith({ data: ['Bob'] });

        first.connection.disconnect();
        expect(sources[0].close).toHaveBeenCalledOnce();
        expect(sources[1].close).not.toHaveBeenCalled();
        second.connection.disconnect();
        expect(sources[1].close).toHaveBeenCalledOnce();
        expect(fetch).not.toHaveBeenCalled();
    });

    it('should keep pooling and the legacy control POSTs when disabled with an event source factory', () => {
        Globals.querySingleRequestSubscribe = false;
        // Without a factory the tab's stream carries its own subscriptions; a factory can only send a GET, so it keeps the control POSTs.
        Globals.eventSourceFactory = url => new EventSource(url);
        const first = subscribe();
        const second = subscribe();
        expect(sources).toHaveLength(1);
        expect(sources[0].encoded).toBeNull();
        sources[0].connected('pool', true);
        expect(fetch).toHaveBeenCalledTimes(2);
        expect(fetch.mock.calls.every(([url, options]) => String(url).endsWith('/subscribe') && options?.method === 'POST')).toBe(true);
        first.connection.disconnect();
        expect(sources[0].close).not.toHaveBeenCalled();
        expect(String(fetch.mock.lastCall?.[0])).toMatch(/\/unsubscribe$/);
        second.connection.disconnect();
    });

    it.each(['older server', 'oversize', 'custom headers'] as const)('should fall back to a control POST for %s', reason => {
        if (reason === 'custom headers') descriptor.httpHeadersCallback = () => new Headers({ 'x-custom': 'example' });
        const { connection } = subscribe(reason === 'oversize' ? { arg: 'é'.repeat(4096) } : undefined);
        const [source] = sources;
        expect(source.encoded !== null).toBe(reason === 'older server');
        source.connected('fallback', reason === 'older server' ? undefined : true);
        expect(sources).toHaveLength(1);
        expect(fetch).toHaveBeenCalledOnce();
        const [url, options] = fetch.mock.calls[0];
        expect(String(url)).toMatch(/\/subscribe$/);
        expect(options?.method).toBe('POST');
        expect(JSON.parse(options!.body as string).connectionId).toBe('fallback');
        if (reason === 'custom headers') expect(options?.headers).toMatchObject({ 'x-custom': 'example' });
        connection.disconnect();
    });

    it('should re-send the subscription on reconnect', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        const [source] = sources;
        source.connected('first', true);
        source.onerror?.();
        await vi.advanceTimersByTimeAsync(1000);
        expect(sources).toHaveLength(2);
        expect(sources[1].encoded).toBeTruthy();
        expect(sources[1].encoded).toBe(source.encoded);
        sources[1].connected('replacement', true);
        expect(fetch).not.toHaveBeenCalled();
        connection.disconnect();
    });

    it('should fall back to a control POST once when the opening GET fails before Connected', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        expect(sources[0].encoded).toBeTruthy();
        sources[0].onerror?.();
        await vi.advanceTimersByTimeAsync(1000);
        expect(sources).toHaveLength(2);
        expect(sources[1].encoded).toBeNull();
        sources[1].connected('fallback', true);
        expect(fetch).toHaveBeenCalledOnce();
        connection.disconnect();
    });

    async function failBeforeConnectedThenRecover(source: FakeEventSource, supportsSingleRequestSubscribe?: boolean) {
        const count = sources.length;
        source.onerror?.();
        await vi.advanceTimersByTimeAsync(30_000);
        expect(sources).toHaveLength(count + 1);
        const fallback = sources[sources.length - 1];
        fallback.connected(`fallback-${sources.length}`, supportsSingleRequestSubscribe);
        return fallback;
    }

    async function dropConnection(source: FakeEventSource) {
        const count = sources.length;
        source.onerror?.();
        await vi.advanceTimersByTimeAsync(30_000);
        expect(sources).toHaveLength(count + 1);
        return sources[sources.length - 1];
    }

    it('should retry single-request subscription after a transient failure once the fallback reports support', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        const fallback = await failBeforeConnectedThenRecover(sources[0], true);
        expect(fallback.encoded).toBeNull();
        const next = await dropConnection(fallback);
        expect(next.encoded).toBe(sources[0].encoded);
        fetch.mockClear();
        next.connected('single-request', true);
        expect(fetch).not.toHaveBeenCalled();
        connection.disconnect();
    });

    it('should keep the control POST after a failure when the fallback does not report support', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        const fallback = await failBeforeConnectedThenRecover(sources[0]);
        const next = await dropConnection(fallback);
        expect(next.encoded).toBeNull();
        connection.disconnect();
    });

    it('should keep the control POST when the retry also fails before Connected', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        const firstFallback = await failBeforeConnectedThenRecover(sources[0], true);
        const retry = await dropConnection(firstFallback);
        expect(retry.encoded).toBeTruthy();
        const secondFallback = await failBeforeConnectedThenRecover(retry, true);
        expect(secondFallback.encoded).toBeNull();
        const next = await dropConnection(secondFallback);
        expect(next.encoded).toBeNull();
        connection.disconnect();
    });

    it('should keep the control POST when the retry lands on a replica without support before failing again', async () => {
        vi.useFakeTimers();
        const { connection } = subscribe();
        const firstFallback = await failBeforeConnectedThenRecover(sources[0], true);
        const retry = await dropConnection(firstFallback);
        expect(retry.encoded).toBeTruthy();
        retry.connected('legacy-replica');
        const refused = await dropConnection(retry);
        expect(refused.encoded).toBeTruthy();
        const secondFallback = await failBeforeConnectedThenRecover(refused, true);
        const next = await dropConnection(secondFallback);
        expect(next.encoded).toBeNull();
        connection.disconnect();
    });

    it('should keep the control POST and its headers when a factory is set and callbacks supply headers', () => {
        const eventSourceFactory = vi.fn((url: string) => createSource(url) as unknown as EventSource);
        Globals.eventSourceFactory = eventSourceFactory;
        descriptor.httpHeadersCallback = () => ({ 'x-tenant': 'acme' });
        const { connection } = subscribe();
        expect(sources[0].encoded).toBeNull();
        sources[0].connected('factory', true);
        expect(JSON.parse(fetch.mock.calls[0][1]!.body as string).connectionId).toBe('factory');
        expect(fetch.mock.calls[0][1]?.headers).toMatchObject({ 'x-tenant': 'acme' });
        connection.disconnect();
    });

    it('should stay off by default even with a factory and no headers', () => {
        Globals.querySingleRequestSubscribe = false;
        Globals.eventSourceFactory = vi.fn((url: string) => createSource(url) as unknown as EventSource);
        const { connection } = subscribe();
        expect(sources[0].encoded).toBeNull();
        connection.disconnect();
    });

    it('should use the scoped opt-in and factory when no callback supplies headers', () => {
        Globals.querySingleRequestSubscribe = false;
        const eventSourceFactory = vi.fn((url: string) => createSource(url) as unknown as EventSource);
        descriptor.requestDefaults = {
            observableQuery: {
                queryDirectMode: false, queryTransportMethod: QueryTransportMethod.ServerSentEvents, queryConnectionCount: 1,
                querySingleRequestSubscribe: true, observableQueryTransferMode: ObservableQueryTransferMode.Full, eventSourceFactory,
            },
        };
        const { connection } = subscribe();
        expect(eventSourceFactory).toHaveBeenCalledOnce();
        expect(sources[0].body.request.transferMode).toBe('full');
        sources[0].connected('scoped', true);
        expect(fetch).not.toHaveBeenCalled();
        connection.disconnect();
    });
}));
