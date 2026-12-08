// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { AvailabilityNode } from './AvailabilityNode.js';

/**
 * The structure of an application as the proxy generator emits it: modules, features, sub-features and slices as nested
 * objects, and each part (a command or read model) as the full name the server knows it by.
 */
export interface AvailabilityShape {
    readonly [name: string]: AvailabilityShape | string;
}

/**
 * The tree you navigate to ask about availability, with the shape of an {@link AvailabilityShape}.
 *
 * Every level and every part is an {@link AvailabilityNode}, so `tree.Fleet.Commercial.isAvailable` is a plain value.
 * `isAvailable` and `reason` are reserved: a level or part cannot be named like that.
 */
export type AvailabilityTree<TShape extends AvailabilityShape> = AvailabilityNode & {
    readonly [K in Exclude<keyof TShape, keyof AvailabilityNode>]: TShape[K] extends AvailabilityShape
        ? AvailabilityTree<TShape[K]>
        : AvailabilityNode;
};
