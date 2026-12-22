// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { an_abandoned_hub_connection, transports } from './given/an_abandoned_hub_connection.js';
import { observableQueryConnectionAbandoned } from '../observableQueryConnectionAbandoned.js';

for (const [transport, createHub] of transports) describe(`when the reconnect policy gives up on a ${transport} hub connection`, () => {
    let context: an_abandoned_hub_connection;

    beforeEach(() => {
        context = new an_abandoned_hub_connection(createHub);
    });

    afterEach(() => context.dispose());

    for (const hasData of [false, true]) describe(`and the query ${hasData ? 'already has data' : 'has had no result'}`, () => {
        beforeEach(() => {
            if (hasData) {
                context.hub.announce();
                context.hub.push({ isSuccess: true, data: ['first'] });
            }
            context.results.length = 0;
            context.abandon();
        });

        it('should give the query one result', () => context.results.length.should.equal(1));
        it('should tell that the connection was abandoned', () =>
            context.results[0].errorCode!.should.equal(observableQueryConnectionAbandoned));
        it('should be a settled failure', () => {
            context.results[0].isReady.should.be.true;
            context.results[0].isSuccess.should.be.false;
            context.results[0].hasExceptions.should.be.true;
        });
        it('should not carry data', () => context.results[0].hasData.should.be.false);
        it('should keep the subscription', () => context.hub.connection.queryCount.should.equal(1));
    });

    describe('and a subscriber throws', () => {
        let other: QueryResultCount;

        beforeEach(() => {
            other = { count: 0 };
            vi.spyOn(console, 'error').mockImplementation(() => undefined);
            context.hub.connection.subscribe('q1', { queryName: 'MyQuery' }, () => { throw new Error('Broken subscriber'); });
            context.hub.connection.subscribe('q2', { queryName: 'Other' }, () => other.count++);
            context.abandon();
        });

        afterEach(() => vi.restoreAllMocks());

        it('should still tell the other query', () => other.count.should.equal(1));
    });
});

type QueryResultCount = { count: number };
