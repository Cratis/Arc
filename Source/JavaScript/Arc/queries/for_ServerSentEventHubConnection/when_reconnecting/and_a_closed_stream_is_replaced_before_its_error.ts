// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import sinon from 'sinon';
import { given } from '../../../given.js';
import { ConnectionProof } from '../../ConnectionProof.js';
import { a_server_sent_event_hub_connection } from '../given/a_server_sent_event_hub_connection.js';

describe('when a closed stream is replaced before its error is raised', given(a_server_sent_event_hub_connection, context => {
    let clock: sinon.SinonFakeTimers;

    beforeEach(() => {
        context.setup();
        clock = sinon.useFakeTimers();
        context.connection.subscribe('q1', { queryName: 'MyQuery' }, sinon.stub());
        context.simulateOpen();
        context.simulateMessage({ type: 'Connected', payload: 'connection' });
        context.fakeEventSource.readyState = 2;
        context.connection.subscribe('q2', { queryName: 'Other' }, sinon.stub());
        context.policy.reset.resetHistory();
        clock.tick(ConnectionProof.QuietPeriodMs);
    });

    afterEach(() => {
        context.connection.dispose();
        clock.restore();
        sinon.restore();
    });

    it('should open a new stream', () => context.eventSources.length.should.equal(2));
    it('should not close the closed stream again', () => context.eventSources[0].close.called.should.be.false);
    it('should not let the closed stream start the reconnect policy over', () => context.policy.reset.called.should.be.false);
}));
