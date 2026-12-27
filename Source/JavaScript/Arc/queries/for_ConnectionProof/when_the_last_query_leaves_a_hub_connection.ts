// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { an_abandoned_hub_connection, transports } from '../for_AbandonedConnection/given/an_abandoned_hub_connection.js';

for (const [transport, createHub] of transports) describe(`when the last query leaves a ${transport} hub connection that never proved useful`, () => {
    let context: an_abandoned_hub_connection;

    beforeEach(() => {
        context = new an_abandoned_hub_connection(createHub);
        context.hub.announce();
        context.hub.lose();
        context.hub.policy.reset.resetHistory();
        context.hub.connection.unsubscribe('q1');
    });

    afterEach(() => context.dispose());

    it('should start the reconnect policy over for the next query', () => context.hub.policy.reset.calledOnce.should.be.true);
});
