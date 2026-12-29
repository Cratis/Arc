// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { a_stream_per_subscription } from '../given/a_stream_per_subscription.js';

// An instance that goes away mid-release answers 502, or ends the stream it served. Either way the subscription opens again with
// the same POST on whichever instance answers, and never falls back to a control POST that would have to reach the lost one.
describe('when a stream per subscription is lost before and after it connected', given(a_stream_per_subscription, context => {
    const connected = (index: number) =>
        context.streams[index].send({ type: 'Connected', payload: `connection-${index}`, supportsSubscriptionRevisions: true, supportsSingleRequestSubscribe: true, keepAliveIntervalMs: 0 });

    beforeEach(async () => {
        context.open(502);
        context.connection.subscribe('query', { queryName: 'Items' }, context.callback);
        await context.settle();
        context.policy.schedule.lastCall.args[0]();
        await context.settle();
        connected(1);
        await context.settle();
        context.streams[1].end();
        await context.settle();
        context.policy.schedule.lastCall.args[0]();
        await context.settle();
        connected(2);
        context.streams[2].send({ type: 'QueryResult', queryId: 'query', revision: 1, payload: { data: ['again'] } });
        await context.settle();
    });

    afterEach(() => {
        context.connection.dispose();
        sinon.restore();
    });

    it('should open every stream with the same POST', () =>
        expect(context.callsTo('/.cratis/queries/sse').map(call => (call.args[1] as RequestInit).body)).toEqual(Array(3).fill(JSON.stringify({ queryId: 'query', request: { queryName: 'Items' }, revision: 1 }))));
    it('should never subscribe by a control POST', () => expect(context.callsTo('/subscribe')).toHaveLength(0));
    it('should never open a GET', () => expect(context.eventSources).toHaveLength(0));
    it('should deliver the results of the new stream', () => sinon.assert.calledWith(context.callback, { data: ['again'] }));
}));
