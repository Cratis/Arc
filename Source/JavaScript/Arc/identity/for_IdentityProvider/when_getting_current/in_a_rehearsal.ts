// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Globals } from '../../../Globals.js';
import { IdentityProvider } from '../../IdentityProvider.js';
import { an_identity_provider } from '../given/an_identity_provider.js';
import { given } from '../../../given.js';

describe('when getting current in a rehearsal', given(an_identity_provider, context => {
    beforeEach(async () => {
        context.serverReports({ id: 'u', name: 'U', roles: [], details: {}, rehearsal: 'staging' });
        await IdentityProvider.getCurrent();
    });

    it('should expect that rehearsal on commands', () => {
        Globals.expectedRehearsal!.should.equal('staging');
    });
}));
