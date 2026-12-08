// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useContext, useMemo } from 'react';
import { Availability, AvailabilityShape, AvailabilityTree, buildAvailabilityTree } from '@cratis/arc/availability';
import { AvailabilityContext } from './AvailabilityContext.js';

/**
 * Gets what is available to the current context. The component re-renders when it changes.
 * @returns The current {@link Availability}.
 */
export function useAvailability(): Availability;

/**
 * Gets the tree to navigate for what is available: `availability.Fleet.Commercial.Packages.isAvailable`.
 *
 * Pass the shape the proxy generator emitted. Every level (module, feature, sub-feature, slice) and every part
 * (command or read model) is a node with `isAvailable`, and `reason` when it is not. A level is available when at least one
 * part below it is. There is nothing to call: read the value, and the component re-renders when availability changes.
 * @param shape The generated structure of the application.
 * @returns The tree, typed like the shape.
 */
export function useAvailability<TShape extends AvailabilityShape>(shape: TShape): AvailabilityTree<TShape>;

export function useAvailability<TShape extends AvailabilityShape>(shape?: TShape): Availability | AvailabilityTree<TShape> {
    const availability = useContext(AvailabilityContext);
    return useMemo(() => shape === undefined ? availability : buildAvailabilityTree(shape, availability), [availability, shape]);
}
