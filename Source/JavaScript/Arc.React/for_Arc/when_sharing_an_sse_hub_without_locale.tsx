// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { cleanup, render, waitFor } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { Globals } from '@cratis/arc';
import { HubMessageType, ObservableQueryFor, resetSharedMultiplexer } from '@cratis/arc/queries';
import { Arc } from '../Arc.js';
import { useObservableQuery } from '../queries/useObservableQuery.js';

class RowsQuery extends ObservableQueryFor<object[]> {
    readonly route = '/api/rows';
    readonly queryName = 'Rows';
    readonly defaultValue = [];
    readonly parameterDescriptors = [];
    readonly requiredRequestParameters = [];

    constructor() {
        super(Object, true);
    }
}

function Rows({ id }: { id: string }) {
    useObservableQuery(RowsQuery, { id });
    return null;
}

class HubStream {
    static readonly CLOSED = 2;
    readyState = 1;
    onmessage?: (event: MessageEvent) => void;
    constructor(readonly url: string) {}
    close() { this.readyState = HubStream.CLOSED; }
    connected() {
        this.onmessage?.(new MessageEvent('message', {
            data: JSON.stringify({ type: HubMessageType.Connected, payload: 'stream-id' }),
        }));
    }
}

const originalGlobals = { ...Globals };
afterEach(() => {
    cleanup();
    resetSharedMultiplexer();
    Object.assign(Globals, originalGlobals);
    vi.unstubAllGlobals();
});

it.each([false, true])('shares one EventSource across rerenders and hook queries (provider headers=%s)', async providerHeaders => {
    vi.stubGlobal('EventSource', HubStream);
    const streams: HubStream[] = [];
    const eventSourceFactory = (url: string) => {
        const stream = new HubStream(url);
        streams.push(stream);
        return stream as unknown as EventSource;
    };
    const fetch = vi.fn<typeof globalThis.fetch>(async url => String(url).includes('/.cratis/queries/sse/')
        ? new Response(undefined, { status: 204 })
        : Response.json({ id: '', name: '', roles: [], details: {} }));
    vi.stubGlobal('fetch', fetch);
    let currentProfile = 'initial';
    const view = (ids: string[], generation: number) => (
        <Arc origin="http://localhost" eventSourceFactory={eventSourceFactory} queryCacheRetentionMs={0}
            httpHeadersCallback={providerHeaders ? () => ({ 'X-Profile': `${generation}:${currentProfile}` }) : undefined}>
            {ids.map(id => <Rows key={id} id={id} />)}
        </Arc>
    );
    const rendered = render(view(['one', 'two'], 1));
    expect(streams).toHaveLength(1);
    expect(new URL(streams[0].url).searchParams.has('_cratisUiCulture')).toBe(false);

    currentProfile = 'connected';
    streams[0].connected();
    currentProfile = 'added';
    rendered.rerender(view(['one', 'two', 'three'], 2));
    expect(streams).toHaveLength(1);

    currentProfile = 'leaving';
    rendered.rerender(view([], 3));
    const controlRequests = () => fetch.mock.calls.filter(([url]) => String(url).includes('/.cratis/queries/sse/'));
    await waitFor(() => expect(controlRequests()).toHaveLength(6));
    const profiles = controlRequests().map(([, init]) => new Headers(init?.headers).get('X-Profile'));
    expect(profiles.slice(0, 3)).toEqual(providerHeaders ? ['1:connected', '1:connected', '2:added'] : [null, null, null]);
    expect(profiles.slice(3)).toEqual(providerHeaders ? ['3:leaving', '3:leaving', '3:leaving'] : [null, null, null]);
});
