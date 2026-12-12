// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { SwitchingStatus } from './SwitchingStatus.js';

export type IdentityProviderResult = {
    id: string;
    name: string;
    roles: string[];
    details: object;

    /** The rehearsal the request ran in, or null for production. Absent when the server does not report it. */
    rehearsal?: string | null;

    /** What the caller can switch. Absent when the server does not report it. */
    switching?: SwitchingStatus;
};
