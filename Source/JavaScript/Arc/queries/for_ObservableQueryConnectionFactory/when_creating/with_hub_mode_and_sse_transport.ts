// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { it } from 'vitest';
import { Globals } from '../../../Globals.js';
import { given } from '../../../given.js';
import { createObservableQueryConnection } from '../../ObservableQueryConnectionFactory.js';
import { resetSharedMultiplexer } from '../../ObservableQueryMultiplexer.js';
import { QueryTransportMethod } from '../../QueryTransportMethod.js';
import { HubMessageType } from '../../WebSocketHubConnection.js';
import { a_descriptor } from '../given/a_descriptor.js';

class FakeEventSource {
    static readonly CLOSED = 2;
    static readonly OPEN = 1;
    onmessage?: (event: { data: string }) => void;
    onerror?: () => void;
    readyState = FakeEventSource.OPEN;
    readonly close = vi.fn(() => { this.readyState = FakeEventSource.CLOSED; });

    constructor(readonly url: string) { }

    connected(connectionId: string): void {
        this.onmessage?.({ data: JSON.stringify({ type: HubMessageType.Connected, payload: connectionId, keepAliveIntervalMs: 0, supportsSubscriptionRevisions: true }) });
    }
}

describe('when creating with hub mode and SSE transport', given(a_descriptor, context => {
    let sources: FakeEventSource[];
    let restoreGlobals: () => void;
    const neverAnswers = () => new Promise<Response>(() => { });
    const fetch = vi.fn<typeof globalThis.fetch>();

    const posts = (path: string) => fetch.mock.calls.filter(([url, init]) => new URL(String(url)).pathname === path && init?.method === 'POST');
    const subscribe = (args: object) => createObservableQueryConnection({ ...context.descriptor }).connect(vi.fn(), args);

    beforeEach(() => {
        sources = [];
        const { queryStreamCarriesSubscriptions, eventSourceFactory, queryConnectionCount } = Globals;
        restoreGlobals = () => Object.assign(Globals, {
            queryStreamCarriesSubscriptions, eventSourceFactory, queryConnectionCount,
            queryDirectMode: context.originalDirectMode, queryTransportMethod: context.originalTransportMethod,
        });
        Globals.queryTransportMethod = QueryTransportMethod.ServerSentEvents;
        Globals.queryDirectMode = false;
        Globals.queryConnectionCount = 1;
        Globals.eventSourceFactory = undefined;
        fetch.mockReset();
        fetch.mockImplementation((url, init) => init?.method === 'POST' && new URL(String(url)).pathname === '/.cratis/queries/sse'
            ? neverAnswers()
            : Promise.resolve({ ok: true } as Response));
        vi.stubGlobal('fetch', fetch);
        vi.stubGlobal('EventSource', Object.assign(function (url: string) {
            const source = new FakeEventSource(url);
            sources.push(source);
            return source;
        }, FakeEventSource));
        vi.useFakeTimers();
    });

    afterEach(() => {
        resetSharedMultiplexer();
        restoreGlobals();
        vi.unstubAllGlobals();
        vi.useRealTimers();
    });

    describe('and nothing else is chosen', () => {
        beforeEach(() => {
            Globals.queryStreamCarriesSubscriptions = false;
            subscribe({ name: 'first' });
            sources[0].connected('the-tunnel');
            subscribe({ name: 'second' });
            vi.advanceTimersByTime(1000);
        });

        it('should keep one stream for the tab', () => expect(sources).toHaveLength(1));
        it('should add each query to it with a subscribe request', () => expect(posts('/.cratis/queries/sse/subscribe')).toHaveLength(2));
        it('should name the tunnel in every subscribe request', () =>
            expect(posts('/.cratis/queries/sse/subscribe').map(([, init]) => JSON.parse(String(init!.body)).connectionId)).toEqual(['the-tunnel', 'the-tunnel']));
        it('should not open a stream that carries subscriptions', () => expect(posts('/.cratis/queries/sse')).toHaveLength(0));
    });

    describe('and the stream is asked to carry its subscriptions', () => {
        beforeEach(() => {
            Globals.queryStreamCarriesSubscriptions = true;
            subscribe({ name: 'first' });
            vi.advanceTimersByTime(1000);
            subscribe({ name: 'second' });
            vi.advanceTimersByTime(1000);
        });

        it('should open a stream with the whole set each time the set changes', () =>
            expect(posts('/.cratis/queries/sse').map(([, init]) => JSON.parse(String(init!.body)).subscriptions.length)).toEqual([1, 2]));
        it('should send no subscribe requests', () => expect(posts('/.cratis/queries/sse/subscribe')).toHaveLength(0));
    });
}));
