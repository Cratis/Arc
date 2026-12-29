// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { a_stream_per_subscription } from '../given/a_stream_per_subscription.js';

describe('when opening a stream per subscription and the server takes the POST', given(a_stream_per_subscription, context => {
    let request: RequestInit;
    let signal: AbortSignal;

    beforeEach(async () => {
        context.open();
        context.connection.subscribe('query', { queryName: 'Items', arguments: { name: 'é'.repeat(4096) } }, context.callback);
        await context.settle();
        context.streams[0].send({ type: 'Connected', payload: 'connection', supportsSubscriptionRevisions: true, supportsSingleRequestSubscribe: true, keepAliveIntervalMs: 0 });
        context.streams[0].send({ type: 'QueryResult', queryId: 'query', revision: 1, payload: { data: ['first'] } });
        await context.settle();
        request = context.callsTo('/.cratis/queries/sse')[0].args[1] as RequestInit;
        signal = request.signal!;
        context.connection.unsubscribe('query');
        await context.settle();
    });

    afterEach(() => {
        context.connection.dispose();
        sinon.restore();
    });

    it('should open the stream with a POST', () => expect(request.method).toBe('POST'));
    it('should carry the subscription in the body, however large', () =>
        expect(JSON.parse(request.body as string)).toEqual({ queryId: 'query', request: { queryName: 'Items', arguments: { name: 'é'.repeat(4096) } }, revision: 1 }));
    it('should send the headers of the subscription', () => expect((request.headers as Headers).get('x-tenant')).toBe('acme'));
    it('should ask for an event stream', () => expect((request.headers as Headers).get('Accept')).toBe('text/event-stream'));
    it('should deliver the results of the stream', () => sinon.assert.calledWith(context.callback, { data: ['first'] }));
    it('should not subscribe by a control POST', () => expect(context.callsTo('/subscribe')).toHaveLength(0));
    it('should unsubscribe by ending the request', () => expect(signal.aborted).toBe(true));
    it('should not unsubscribe by a control POST', () => expect(context.callsTo('/unsubscribe')).toHaveLength(0));
}));
