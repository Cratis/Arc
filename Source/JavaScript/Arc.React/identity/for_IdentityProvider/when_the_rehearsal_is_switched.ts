// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { given } from '../../given.js';
import { an_identity_provider } from './given/an_identity_provider.js';

describe('when the rehearsal is switched', given(an_identity_provider, context => {
    let initialRehearsal: string | undefined;
    let reconnectsAfterFirstLoad: number;
    let reconnectsAfterUnchangedRefresh: number;

    beforeEach(async () => {
        context.reconnectQueries.resetHistory();
        context.setupSuccessfulIdentityFetch('user-123', 'John Doe');
        context.answerFetchInRehearsal(null);
        context.renderProvider();
        await context.waitForAsyncUpdates();
        await context.flush();
        initialRehearsal = context.capturedIdentity!.rehearsal;
        reconnectsAfterFirstLoad = context.reconnectQueries.callCount;

        await context.refreshIdentity();
        reconnectsAfterUnchangedRefresh = context.reconnectQueries.callCount;

        context.answerFetchInRehearsal('Staging', { tenant: 'fixed', rehearsal: 'selectable', user: 'fixed', overrides: 'narrow' });
        await context.refreshIdentity();
    });

    afterEach(() => context.cleanup());

    it('should start in production', () => (initialRehearsal === undefined).should.be.true);
    it('should not reconnect for the first identity', () => reconnectsAfterFirstLoad.should.equal(0));
    it('should not reconnect when the rehearsal stays the same', () => reconnectsAfterUnchangedRefresh.should.equal(0));
    it('should report the new rehearsal', () => context.capturedIdentity!.rehearsal!.should.equal('Staging'));
    it('should report what the caller can switch', () => context.capturedIdentity!.switching!.overrides.should.equal('narrow'));
    it('should reconnect the observable queries once', () => context.reconnectQueries.callCount.should.equal(1));
}));
