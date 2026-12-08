// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * What every node of an availability tree says: whether anything below it can be used.
 */
export interface AvailabilityNode {
    /**
     * Whether the node is available. A part is available when the server does not list it. A module, feature, sub-feature or
     * slice is available when at least one part below it is. Until the first decision has arrived nothing is available.
     */
    readonly isAvailable: boolean;

    /** Why the node is not available: `NotAvailable` or `Suspended`; undefined when it is available or nothing is known yet. */
    readonly reason?: string;
}
