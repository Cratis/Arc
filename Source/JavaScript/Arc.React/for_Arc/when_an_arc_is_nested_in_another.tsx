// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { cleanup, render } from '@testing-library/react';
import { Globals } from '@cratis/arc';
import { IdentityProvider } from '@cratis/arc/identity';
import { afterEach, beforeEach, describe, it, vi } from 'vitest';
import { Arc } from '../Arc.js';

const originalGlobals = { ...Globals };
const originalIdentity = { origin: IdentityProvider.origin, apiBasePath: IdentityProvider.apiBasePath };

describe('when an Arc is nested in another', () => {
    beforeEach(() => {
        vi.stubGlobal('fetch', vi.fn(async () => Response.json({ id: '', name: '', roles: [], details: {} })));
        render(
            <Arc microservice="host" apiBasePath="/host">
                <Arc microservice="part" apiBasePath="/m/part">
                    <span />
                </Arc>
            </Arc>);
    });

    afterEach(() => {
        cleanup();
        Object.assign(Globals, originalGlobals);
        IdentityProvider.setOrigin(originalIdentity.origin);
        IdentityProvider.setApiBasePath(originalIdentity.apiBasePath);
        vi.unstubAllGlobals();
    });

    it('should keep the outer API base path for commands and queries made outside React', () => Globals.apiBasePath.should.equal('/host'));
    it('should keep the outer microservice', () => Globals.microservice.should.equal('host'));
    it('should keep the outer API base path for the identity', () => IdentityProvider.apiBasePath.should.equal('/host'));
});
