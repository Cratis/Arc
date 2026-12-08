// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { Availability } from '../Availability.js';
import { buildAvailabilityTree } from '../buildAvailabilityTree.js';

describe('when building a tree and one part of a slice is not available', () => {
    const shape = {
        Fleet: {
            Commercial: {
                Packages: {
                    Registering: { RegisterPackage: 'Fleet.Commercial.Packages.Registering.RegisterPackage' },
                    Listing: { Package: 'Fleet.Commercial.Packages.Listing.Package' }
                }
            }
        }
    } as const;
    const availability = new Availability([{
        name: 'Fleet.Commercial.Packages.Registering.RegisterPackage', module: 'Fleet', feature: 'Commercial.Packages', slice: 'Registering', reason: 'NotAvailable'
    }]);
    const tree = buildAvailabilityTree(shape, availability);

    it('should not make the part available', () => tree.Fleet.Commercial.Packages.Registering.RegisterPackage.isAvailable.should.be.false);
    it('should not make the slice available', () => tree.Fleet.Commercial.Packages.Registering.isAvailable.should.be.false);
    it('should give the reason on the slice', () => tree.Fleet.Commercial.Packages.Registering.reason!.should.equal('NotAvailable'));
    it('should keep the other slice available', () => tree.Fleet.Commercial.Packages.Listing.isAvailable.should.be.true);
    it('should keep the sub-feature available while a slice below it is', () => tree.Fleet.Commercial.Packages.isAvailable.should.be.true);
    it('should keep the module available', () => tree.Fleet.isAvailable.should.be.true);
    it('should have no reason on what is available', () => (tree.Fleet.reason === undefined).should.be.true);
});
