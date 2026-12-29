// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { a_stream_per_subscription } from '../given/a_stream_per_subscription.js';

describe('when opening a stream per subscription and the caller is refused', given(a_stream_per_subscription, context => {
    beforeEach(async () => {
        context.open(403);
        context.connection.subscribe('query', { queryName: 'Items' }, context.callback);
        await context.settle();
    });

    afterEach(() => {
        context.connection.dispose();
        sinon.restore();
    });

    it('should tell the subscriber it is not authorized', () => expect(context.callback.firstCall.args[0].isAuthorized).toBe(false));
    it('should not try again', () => expect(context.policy.schedule.called).toBe(false));
    it('should not hold the subscription', () => expect(context.connection.queryCount).toBe(0));
}));
