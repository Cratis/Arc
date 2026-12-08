// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from '../Availability.js';
import { buildAvailabilityTree } from '../buildAvailabilityTree.js';

describe('when building a tree and every part below a feature is suspended', () => {
    const shape = {
        Fleet: {
            Commercial: { Registering: { Register: 'A.Register' }, Listing: { Package: 'A.Package' } },
            Operations: { Docking: { Dock: 'A.Dock' } }
        }
    } as const;
    const availability = new Availability([
        { name: 'A.Register', module: 'Fleet', feature: 'Commercial', slice: 'Registering', reason: 'Suspended' },
        { name: 'A.Package', module: 'Fleet', feature: 'Commercial', slice: 'Listing', reason: 'Suspended' }
    ]);
    const tree = buildAvailabilityTree(shape, availability);

    it('should make the feature not available', () => tree.Fleet.Commercial.isAvailable.should.be.false);
    it('should say it is suspended', () => tree.Fleet.Commercial.reason!.should.equal('Suspended'));
    it('should keep the module available through the other feature', () => tree.Fleet.isAvailable.should.be.true);
    it('should keep the other feature available', () => tree.Fleet.Operations.isAvailable.should.be.true);
});
