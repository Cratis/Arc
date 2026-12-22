// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import type { ObservableQueryRequestOptions } from '../../../RequestDefaults.js';
import { ServerSentEventHubConnection } from '../../ServerSentEventHubConnection.js';
import { a_server_sent_event_hub_connection } from '../given/a_server_sent_event_hub_connection.js';

describe('when an SSE connection is abandoned while a subscription waits to retry', given(a_server_sent_event_hub_connection, context => {
    let clock: sinon.SinonFakeTimers;

    const connected = () => {
        context.simulateOpen();
        context.simulateMessage({
            type: 'Connected', payload: 'connection', supportsSubscriptionRevisions: true, supportsUnavailable: true,
            supportsSingleRequestSubscribe: true, keepAliveIntervalMs: 0,
        });
    };

    beforeEach(() => {
        context.setup();
        clock = sinon.useFakeTimers();
        const options = { querySingleRequestSubscribe: true } as ObservableQueryRequestOptions;
        context.connection = new ServerSentEventHubConnection('/hub', '/subscribe', '/unsubscribe', '', undefined, undefined, context.policy, undefined, options);
        context.connection.subscribe('first', { queryName: 'Items' }, sinon.stub());
        connected();
        context.simulateMessage({ type: 'Unavailable', queryId: 'first', revision: 1 });

        context.policy.schedule.returns(false);
        context.simulateError();
        context.policy.schedule.returns(true);
        context.policy.schedule.resetHistory();
        context.connection.subscribe('second', { queryName: 'Other' }, sinon.stub());
        connected();
        clock.tick(30000);
    });

    afterEach(() => {
        context.connection.dispose();
        clock.restore();
        sinon.restore();
    });

    it('should keep the connection that replaced it', () => {
        expect(context.eventSources).toHaveLength(2);
        expect(context.eventSources[1].close.called).toBe(false);
    });
    it('should not schedule a reconnect', () => expect(context.policy.schedule.called).toBe(false));
}));
