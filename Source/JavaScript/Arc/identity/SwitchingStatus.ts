// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

/**
 * Whether something can be switched: the caller may switch it, there is nothing to switch, or it is not allowed.
 */
export type SwitchingState = 'selectable' | 'fixed' | 'not-allowed';

/**
 * How far the caller may override availability for its own requests.
 */
export type AvailabilityOverridePermission = 'none' | 'narrow' | 'widen';

/**
 * What the caller can switch, as `/.cratis/me` reports it.
 */
export type SwitchingStatus = {
    /** Whether the tenant can be switched. */
    tenant: SwitchingState;

    /** Whether the rehearsal can be switched. */
    rehearsal: SwitchingState;

    /** Whether the user can be switched. Never selectable outside Development. */
    user: SwitchingState;

    /**
     * How far the caller may override availability. Outside Development only inside a rehearsal that allows it, so it is
     * `none` in production.
     */
    overrides: AvailabilityOverridePermission;
};

/**
 * What a server that offers no switching reports: nothing can be switched.
 */
export const fixedSwitching: SwitchingStatus = {
    tenant: 'fixed',
    rehearsal: 'fixed',
    user: 'fixed',
    overrides: 'none'
};
