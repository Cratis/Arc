// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { Globals } from '@cratis/arc';
import { IdentityProvider } from '@cratis/arc/identity';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { Arc } from '../Arc.js';
import { useCommand } from '../commands/useCommand.js';
import { ConfiguredCommand } from '../commands/for_useCommand/ConfiguredCommand.js';
import { useIdentity } from '../identity/useIdentity.js';

const originalGlobals = { ...Globals };
const originalIdentity = {
    origin: IdentityProvider.origin,
    apiBasePath: IdentityProvider.apiBasePath,
    headers: IdentityProvider.httpHeadersCallback,
};
const origins = { staging: 'https://a.test', production: 'https://b.test' };

function mockRequests() {
    const identities = {
        staging: Promise.withResolvers<Response>(),
        production: Promise.withResolvers<Response>(),
    };
    const fetch = vi.fn<typeof globalThis.fetch>(async url => {
        if (String(url) === `${origins.staging}/.cratis/me`) return identities.staging.promise;
        if (String(url) === `${origins.production}/.cratis/me`) return identities.production.promise;
        return Response.json({ isSuccess: true, isValid: true, isAuthorized: true, validationResults: [] });
    });
    vi.stubGlobal('fetch', fetch);
    return {
        resolveIdentity: (scope: keyof typeof origins) => identities[scope].resolve(Response.json({
            id: 'ada', name: 'Ada', roles: [], details: {}, rehearsal: scope === 'staging' ? 'staging' : undefined,
        })),
        commandRequests: () => fetch.mock.calls.filter(([url]) => String(url).endsWith('/save')).map(([url, init]) => [
            String(url), new Headers(init?.headers).get('x-cratis-expected-rehearsal'),
        ]),
    };
}

function Save({ scope }: { scope: keyof typeof origins }) {
    const { isSet } = useIdentity();
    const [command] = useCommand(ConfiguredCommand, { name: 'Ada' });
    return <button disabled={!isSet} onClick={() => void command.execute()}>Save {scope}</button>;
}

afterEach(() => {
    cleanup();
    Object.assign(Globals, originalGlobals, {
        expectedRehearsal: originalGlobals.expectedRehearsal,
        locale: originalGlobals.locale,
    });
    IdentityProvider.setOrigin(originalIdentity.origin);
    IdentityProvider.setApiBasePath(originalIdentity.apiBasePath);
    IdentityProvider.httpHeadersCallback = originalIdentity.headers;
    vi.unstubAllGlobals();
});

describe('when two roots load different rehearsals', () => {
    it.each([
        { order: ['staging', 'production'] as const },
        { order: ['production', 'staging'] as const },
    ])('keeps the command expectations local when identities load in order $order', async ({ order }) => {
        const { resolveIdentity, commandRequests } = mockRequests();
        render(<>
            <Arc origin={origins.staging} locale={{ defaultLocale: 'en' }}>
                <Save scope="staging" />
            </Arc>
            <Arc origin={origins.production} locale={{ defaultLocale: 'en' }}>
                <Save scope="production" />
            </Arc>
        </>);

        for (const scope of order) {
            resolveIdentity(scope);
            await waitFor(() => expect(screen.getByRole('button', { name: `Save ${scope}` })).toHaveProperty('disabled', false));
        }
        fireEvent.click(screen.getByRole('button', { name: 'Save staging' }));
        fireEvent.click(screen.getByRole('button', { name: 'Save production' }));

        await waitFor(() => expect(commandRequests()).toEqual([
            [`${origins.staging}/save`, 'staging'],
            [`${origins.production}/save`, 'production'],
        ]));
    });
});
