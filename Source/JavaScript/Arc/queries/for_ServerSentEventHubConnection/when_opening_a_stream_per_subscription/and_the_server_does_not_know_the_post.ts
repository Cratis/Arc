// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { a_stream_per_subscription } from '../given/a_stream_per_subscription.js';

describe('when opening a stream per subscription and the server does not know the POST', given(a_stream_per_subscription, context => {
    beforeEach(async () => {
        context.open(405);
        context.connection.subscribe('query', { queryName: 'Items' }, context.callback);
        await context.settle();
        context.policy.schedule.lastCall.args[0]();
        await context.settle();
        context.simulateOpen();
        context.simulateMessage({ type: 'Connected', payload: 'legacy', supportsSubscriptionRevisions: true, keepAliveIntervalMs: 0 });
        await context.settle();
    });

    afterEach(() => {
        context.connection.dispose();
        sinon.restore();
    });

    it('should try the POST once', () => expect(context.callsTo('/.cratis/queries/sse')).toHaveLength(1));
    it('should open the stream with a GET', () => expect(context.eventSources).toHaveLength(1));
    it('should subscribe by a control POST on that stream', () =>
        expect(JSON.parse(context.callsTo('/subscribe')[0].args[1].body as string).connectionId).toBe('legacy'));
}));
