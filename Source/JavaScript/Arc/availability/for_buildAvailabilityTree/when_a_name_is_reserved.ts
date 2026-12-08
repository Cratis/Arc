// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from '../Availability.js';
import { buildAvailabilityTree } from '../buildAvailabilityTree.js';

describe('when building a tree with a level named like a member of a node', () => {
    let error: Error | undefined;
    try {
        buildAvailabilityTree({ Fleet: { reason: { Dock: 'A.Dock' } } } as never, Availability.everything);
    } catch (e) {
        error = e as Error;
    }

    it('should refuse it', () => (error !== undefined).should.be.true);
    it('should name where', () => error!.message.should.contain("'Fleet.reason'"));
});
