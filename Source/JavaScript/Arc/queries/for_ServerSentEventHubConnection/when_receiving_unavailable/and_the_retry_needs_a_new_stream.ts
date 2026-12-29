// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import type { ObservableQueryRequestOptions } from '../../../RequestDefaults.js';
import { ServerSentEventHubConnection } from '../../ServerSentEventHubConnection.js';
import { a_server_sent_event_hub_connection } from '../given/a_server_sent_event_hub_connection.js';

describe('when a single-request subscription is unavailable and the retry needs a new stream', given(a_server_sent_event_hub_connection, context => {
    let clock: sinon.SinonFakeTimers;

    beforeEach(() => {
        context.setup();
        clock = sinon.useFakeTimers();
        const options = { querySingleRequestSubscribe: true } as ObservableQueryRequestOptions;
        context.connection = new ServerSentEventHubConnection('/hub', '/subscribe', '/unsubscribe', '', undefined, undefined, context.policy, undefined, options);
        context.connection.subscribe('first', { queryName: 'Items' }, sinon.stub());
        context.simulateOpen();
        context.simulateMessage({
            type: 'Connected', payload: 'connection', supportsSubscriptionRevisions: true, supportsUnavailable: true,
            supportsSingleRequestSubscribe: true, keepAliveIntervalMs: 0,
        });
        context.simulateMessage({ type: 'Unavailable', queryId: 'first', revision: 1 });
        clock.tick(3000);
    });

    afterEach(() => {
        context.connection.dispose();
        clock.restore();
        sinon.restore();
    });

    it('should not count as a lost connection', () => sinon.assert.callOrder(context.policy.reset, context.policy.schedule));
}));
