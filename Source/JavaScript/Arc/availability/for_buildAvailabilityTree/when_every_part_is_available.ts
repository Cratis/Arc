// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from '../Availability.js';
import { buildAvailabilityTree } from '../buildAvailabilityTree.js';

describe('when building a tree for a host that does not use availability', () => {
    const tree = buildAvailabilityTree({ Fleet: { Docking: { Dock: 'A.Dock' } } } as const, Availability.everything);

    it('should make the module available', () => tree.Fleet.isAvailable.should.be.true);
    it('should make the part available', () => tree.Fleet.Docking.Dock.isAvailable.should.be.true);
});
