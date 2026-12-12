// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import { useContext } from 'react';
import { fixedSwitching, type SwitchingStatus } from '@cratis/arc/identity';
import { IdentityProviderContext } from './IdentityProvider.js';

/**
 * The rehearsal the application runs in for the current caller, and what the caller can switch.
 */
export interface RehearsalState {
    /** The rehearsal, or undefined for production. */
    readonly rehearsal?: string;

    /** Whether the application runs in production for the caller. */
    readonly isProduction: boolean;

    /** What the caller can switch. */
    readonly switching: SwitchingStatus;
}

/**
 * Gets the rehearsal the application runs in for the current caller, from `/.cratis/me`.
 * @returns The {@link RehearsalState}.
 */
export function useRehearsal(): RehearsalState {
    const { identity } = useContext(IdentityProviderContext);
    return {
        rehearsal: identity.rehearsal,
        isProduction: !identity.rehearsal,
        switching: identity.switching ?? fixedSwitching
    };
}
