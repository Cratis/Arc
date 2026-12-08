// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from '../Availability.js';
import { buildAvailabilityTree } from '../buildAvailabilityTree.js';

describe('when building a tree before the server has decided', () => {
    const tree = buildAvailabilityTree({ Fleet: { Docking: { Dock: 'A.Dock' } } } as const, Availability.unknown);

    it('should not make the module available', () => tree.Fleet.isAvailable.should.be.false);
    it('should not make the part available', () => tree.Fleet.Docking.Dock.isAvailable.should.be.false);
});
