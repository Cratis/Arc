// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines whether a caller may select a rehearsal and, when not, who to ask.
/// </summary>
public enum RehearsalAccess
{
    /// <summary>
    /// The caller may select the rehearsal.
    /// </summary>
    Selectable = 0,

    /// <summary>
    /// The rehearsal is not available to the caller: the operator grants the audiences it is available for.
    /// </summary>
    NotAvailable = 1,

    /// <summary>
    /// The caller is not permitted to select the rehearsal: the application owner decides who is.
    /// </summary>
    Forbidden = 2
}
