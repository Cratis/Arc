// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { afterEach, expect, it, vi } from 'vitest';
import { Globals, type ICanBeConfigured } from '../index.js';
import { createLocale } from '../localization/index.js';
import { SomeCommand } from '../commands/for_Command/SomeCommand.js';
import { TestQueryFor } from '../queries/for_QueryFor/given/TestQueries.js';
import { TestObservableQuery } from '../queries/for_ObservableQueryFor/given/TestQueries.js';

const defaultHeaders = Globals.httpHeadersCallback;
afterEach(() => {
    Globals.httpHeadersCallback = defaultHeaders;
    delete Globals.locale;
    vi.unstubAllGlobals();
});

function command() {
    const client = new SomeCommand();
    client.route = '/save';
    client.someProperty = 'a value';
    return { client, request: () => client.execute() };
}

function query() {
    const client = new TestQueryFor();
    return { client, request: () => client.perform({ id: '1' }) };
}

function snapshot() {
    const client = new TestObservableQuery();
    return { client, request: () => client.perform({ id: '1' }) };
}

it.each<{ name: string; create: () => { client: ICanBeConfigured; request: () => Promise<unknown> }; inheritsGlobalHeaders: boolean }>([
    { name: 'command', create: command, inheritsGlobalHeaders: true },
    { name: 'query', create: query, inheritsGlobalHeaders: false },
    { name: 'observable snapshot', create: snapshot, inheritsGlobalHeaders: false },
])('reads the current locale and honors case-insensitive overrides for a $name', async ({ create, inheritsGlobalHeaders }) => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ isSuccess: true, isAuthorized: true, isValid: true, data: 'result' }));
    vi.stubGlobal('fetch', fetch);
    const { client, request } = create();
    client.setOrigin('http://localhost');
    const headers = (index: number) => new Headers(fetch.mock.calls[index][1]?.headers);

    const globalHeaders = vi.fn(() => ({ 'X-Global': 'global' }));
    Globals.httpHeadersCallback = globalHeaders;
    await request();
    expect(headers(0).has('Accept-Language')).toBe(false);
    expect(headers(0).has('X-Global')).toBe(inheritsGlobalHeaders);

    Globals.locale = createLocale({ supported: ['en', 'nb'] });
    await request();
    Globals.locale.setLocale('nb');
    await request();
    expect(headers(1).get('Accept-Language')).toBe('en');
    expect(headers(2).get('Accept-Language')).toBe('nb');

    expect(headers(1).has('X-Global')).toBe(inheritsGlobalHeaders);
    expect(headers(2).has('X-Global')).toBe(inheritsGlobalHeaders);

    client.setRequestDefaults?.({
        locale: Globals.locale,
        httpHeadersCallback: () => new Headers({ 'accept-language': 'nb-NO', 'X-Custom': 'default' }),
    });
    await request();
    client.setHttpHeadersCallback(() => [['ACCEPT-LANGUAGE', 'en-GB'], ['x-custom', 'override'], ['aCcEpT', '*/*']]);
    await request();
    expect(headers(3).get('Accept-Language')).toBe('nb-NO');
    expect(headers(4).get('Accept-Language')).toBe('en-GB');
    expect(headers(4).get('X-Custom')).toBe('override');
    expect(headers(4).get('Accept')).toBe('application/json');
    expect(headers(3).has('X-Global')).toBe(false);
    expect(headers(4).has('X-Global')).toBe(false);
    expect(globalHeaders).toHaveBeenCalledTimes(inheritsGlobalHeaders ? 3 : 0);
});
