// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { Globals } from '../../Globals.js';
import { createFetchHelper } from '../../helpers/fetchHelper.js';
import { createScopedIdentityProvider } from '../IdentityProvider.js';

describe('when two scopes load different rehearsals', () => {
    const fetchHelper = createFetchHelper();

    afterEach(() => {
        Globals.expectedRehearsal = undefined;
        fetchHelper.restore();
    });

    it('should retain the rehearsal each scope loaded in', async () => {
        const rehearsal = createScopedIdentityProvider(() => ({ origin: 'https://a.test', apiBasePath: '', headers: () => ({}) }));
        const production = createScopedIdentityProvider(() => ({ origin: 'https://b.test', apiBasePath: '', headers: () => ({}) }));
        const fetch = fetchHelper.stubFetch();
        fetch.withArgs(sinon.match(url => String(url) === 'https://a.test/.cratis/me'))
            .resolves(Response.json({ id: 'ada', name: 'Ada', rehearsal: 'staging' }));
        fetch.withArgs(sinon.match(url => String(url) === 'https://b.test/.cratis/me'))
            .resolves(Response.json({ id: 'ada', name: 'Ada' }));

        await rehearsal.getCurrent();
        await production.getCurrent();

        [rehearsal.expectedRehearsal, production.expectedRehearsal].should.deep.equal(['staging', 'production']);
    });
});
