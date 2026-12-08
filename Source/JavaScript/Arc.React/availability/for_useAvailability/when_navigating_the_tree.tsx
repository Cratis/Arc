// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import React from 'react';
import { render } from '@testing-library/react';
import { Availability } from '@cratis/arc/availability';
import { AvailabilityContext } from '../AvailabilityContext.js';
import { useAvailability } from '../useAvailability.js';

const shape = {
    Fleet: {
        Commercial: { Registering: { RegisterPackage: 'Fleet.Registering.RegisterPackage' } },
        Operations: { Docking: { DockVessel: 'Fleet.Docking.DockVessel' } }
    }
} as const;

describe('when navigating the tree in a component', () => {
    const show = (availability: Availability) => {
        const Probe = () => {
            const tree = useAvailability(shape);
            return <span>{`${tree.Fleet.isAvailable}|${tree.Fleet.Commercial.isAvailable}|${tree.Fleet.Operations.isAvailable}`}</span>;
        };
        const rendered = render(<AvailabilityContext.Provider value={availability}><Probe /></AvailabilityContext.Provider>);
        const text = rendered.container.textContent;
        rendered.unmount();
        return text;
    };

    it('should answer from what the server reported', () =>
        show(new Availability([{ name: 'Fleet.Registering.RegisterPackage', module: 'Fleet', feature: 'Commercial', slice: 'Registering' }]))!.should.equal('true|false|true'));
    it('should treat everything as available without a provider decision', () => show(Availability.everything)!.should.equal('true|true|true'));
    it('should show nothing as available until the server has decided', () => show(Availability.unknown)!.should.equal('false|false|false'));
});
