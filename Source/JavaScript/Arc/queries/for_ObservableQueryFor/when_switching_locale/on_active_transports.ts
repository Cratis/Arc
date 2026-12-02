// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, expect, it, vi } from 'vitest';
import { Globals } from '../../../Globals.js';
import { createLocale } from '../../../localization/index.js';
import { resetSharedMultiplexer } from '../../ObservableQueryMultiplexer.js';
import { QueryTransportMethod } from '../../QueryTransportMethod.js';
import { HubMessageType } from '../../WebSocketHubConnection.js';
import { TestObservableQuery } from '../given/TestQueries.js';

const original = {
    queryTransportMethod: Globals.queryTransportMethod,
    queryDirectMode: Globals.queryDirectMode,
    queryConnectionCount: Globals.queryConnectionCount,
    httpHeadersCallback: Globals.httpHeadersCallback,
    eventSourceFactory: Globals.eventSourceFactory,
};

afterEach(() => {
    resetSharedMultiplexer();
    Object.assign(Globals, original);
    vi.unstubAllGlobals();
});

class Stream {
    static readonly OPEN = 1;
    static readonly CLOSED = 2;
    readyState = Stream.OPEN;
    onmessage?: (event: { data: string }) => void;
    onopen?: () => void;
    onerror?: () => void;
    onclose?: () => void;
    close() { this.readyState = Stream.CLOSED; }
    send = vi.fn();
    constructor(readonly url: string) {}
}

function mockStreams() {
    const streams: Stream[] = [];
    class MockStream extends Stream {
        constructor(url: string) {
            super(url);
            streams.push(this);
        }
    }
    vi.stubGlobal('WebSocket', MockStream);
    vi.stubGlobal('EventSource', MockStream);
    Globals.eventSourceFactory = url => new MockStream(url) as unknown as EventSource;
    return streams;
}

const createStore = () => createLocale({ supported: ['en', 'nb'] });

function localizedQuery(locale = createStore()) {
    const query = new TestObservableQuery();
    query.setOrigin('http://localhost');
    query.setRequestDefaults({ locale });
    return { query, locale };
}

const streamTransports = [
    [QueryTransportMethod.WebSocket, true],
    [QueryTransportMethod.WebSocket, false],
    [QueryTransportMethod.ServerSentEvents, true],
    [QueryTransportMethod.ServerSentEvents, false],
] as const;

it.each(streamTransports)('reopens %s (direct=%s) without interrupting another store or serializing arbitrary headers', (transport, direct) => {
    Globals.queryTransportMethod = transport;
    Globals.queryDirectMode = direct;
    const streams = mockStreams();
    const { query, locale } = localizedQuery();
    const other = localizedQuery();
    query.setHttpHeadersCallback(() => ({ 'X-Custom': 'never-in-url' }));
    const first = query.subscribe(vi.fn(), { id: 'one' });
    const second = other.query.subscribe(vi.fn(), { id: 'two' });
    try {
        const language = (stream: Stream) => new URL(stream.url).searchParams.get('_cratisUiCulture');
        expect(streams.map(language)).toEqual(['en', 'en']);
        locale.setLocale('nb');
        expect(streams.map(language)).toEqual(['en', 'en', 'nb']);
        expect(streams[0].readyState).toBe(Stream.CLOSED);
        expect(streams[1].readyState).toBe(Stream.OPEN);
        expect(new URL(streams[2].url).searchParams.has('X-Custom')).toBe(false);
        first.unsubscribe();
        locale.setLocale('en');
        expect(streams).toHaveLength(3);
    } finally {
        first.unsubscribe();
        second.unsubscribe();
    }
});

it('aborts the old poll, starts a fresh poll, and does not deliver a late old result', async () => {
    Globals.queryTransportMethod = QueryTransportMethod.Polling;
    const replies: ((response: Response) => void)[] = [];
    const fetch = vi.fn<typeof globalThis.fetch>(() => new Promise<Response>(resolve => replies.push(resolve)));
    vi.stubGlobal('fetch', fetch);
    const { query, locale } = localizedQuery();
    const received = vi.fn();
    const subscription = query.subscribe(received, { id: 'one' });
    try {
        locale.setLocale('nb');
        expect(fetch.mock.calls.map(call => new Headers(call[1]?.headers).get('Accept-Language'))).toEqual(['en', 'nb']);
        expect(fetch.mock.calls[0][1]?.signal?.aborted).toBe(true);
        replies[0](Response.json({ data: 'stale', isValid: true, isAuthorized: true }));
        replies[1](Response.json({ data: 'fresh', isValid: true, isAuthorized: true }));
        await vi.waitFor(() => expect(received).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ data: 'fresh' })));
    } finally {
        subscription.unsubscribe();
    }
});

it.each(['nb-NO', 'nb, en;q=0.8'])('uses explicit language %s on SSE POSTs but only a single valid tag on the stream', language => {
    Globals.queryTransportMethod = QueryTransportMethod.ServerSentEvents;
    Globals.queryDirectMode = false;
    const streams = mockStreams();
    const fetch = vi.fn<typeof globalThis.fetch>(async () => new Response(undefined, { status: 204 }));
    vi.stubGlobal('fetch', fetch);
    const { query } = localizedQuery();
    query.setHttpHeadersCallback(() => ({ 'accept-language': language }));
    const subscription = query.subscribe(vi.fn(), { id: 'one' });
    streams[0].onmessage?.({ data: JSON.stringify({ type: HubMessageType.Connected, payload: 'stream-id' }) });
    subscription.unsubscribe();
    expect(new URL(streams[0].url).searchParams.get('_cratisUiCulture')).toBe(language === 'nb-NO' ? language : null);
    expect(fetch.mock.calls.map(call => new Headers(call[1]?.headers).get('Accept-Language'))).toEqual([language, language]);
});

it.each(streamTransports)('does not add a transport selector to %s (direct=%s) when locale is unconfigured', (transport, direct) => {
    Globals.queryTransportMethod = transport;
    Globals.queryDirectMode = direct;
    const streams = mockStreams();
    const query = new TestObservableQuery();
    query.setOrigin('http://localhost');
    query.setHttpHeadersCallback(() => ({ 'Accept-Language': 'nb' }));
    const subscription = query.subscribe(vi.fn(), { id: 'one' });
    try {
        expect(streams).toHaveLength(1);
        expect(new URL(streams[0].url).searchParams.has('_cratisUiCulture')).toBe(false);
    } finally {
        subscription.unsubscribe();
    }
});

it.each([false, true])('reads separate, current SSE control headers on one hub (locale configured=%s)', localized => {
    Globals.queryTransportMethod = QueryTransportMethod.ServerSentEvents;
    Globals.queryDirectMode = false;
    Globals.queryConnectionCount = 1;
    const streams = mockStreams();
    const fetch = vi.fn<typeof globalThis.fetch>(async () => new Response(undefined, { status: 204 }));
    vi.stubGlobal('fetch', fetch);
    const first = new TestObservableQuery();
    const second = new TestObservableQuery();
    if (localized) {
        const locale = createStore();
        first.setRequestDefaults({ locale });
        second.setRequestDefaults({ locale });
    }
    first.setOrigin('http://localhost');
    second.setOrigin('http://localhost');
    first.setHttpHeadersCallback(() => ({ 'X-Profile': 'first before connection' }));
    const firstSubscription = first.subscribe(vi.fn(), { id: 'one' });
    first.setHttpHeadersCallback(() => ({ 'X-Profile': 'first on connection' }));
    Globals.httpHeadersCallback = () => ({ 'X-Profile': 'global on subscribe' });
    const secondSubscription = second.subscribe(vi.fn(), { id: 'two' });
    try {
        expect(streams).toHaveLength(1);
        streams[0].onmessage?.({ data: JSON.stringify({ type: HubMessageType.Connected, payload: 'stream-id' }) });
        first.setHttpHeadersCallback(() => ({ 'X-Profile': 'first on unsubscribe' }));
        Globals.httpHeadersCallback = () => ({ 'X-Profile': 'global on unsubscribe' });
        firstSubscription.unsubscribe();
        secondSubscription.unsubscribe();
        expect(fetch.mock.calls.map(call => new Headers(call[1]?.headers).get('X-Profile'))).toEqual([
            'first on connection', localized ? null : 'global on subscribe',
            'first on unsubscribe', localized ? null : 'global on unsubscribe',
        ]);
    } finally {
        firstSubscription.unsubscribe();
        secondSubscription.unsubscribe();
    }
});
