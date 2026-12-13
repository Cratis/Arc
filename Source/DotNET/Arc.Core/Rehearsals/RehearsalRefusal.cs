// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines why a request asking for a rehearsal was refused.
/// </summary>
public enum RehearsalRefusal
{
    /// <summary>
    /// The rehearsal header is malformed, for example sent more than once or not a valid name. A name that is not valid
    /// cannot be declared, so its wire form is <c>undeclared</c>.
    /// </summary>
    Malformed = 0,

    /// <summary>
    /// The application does not declare the rehearsal.
    /// </summary>
    Undeclared = 1,

    /// <summary>
    /// The host is behind AuthProxy and the forwarded identity proof does not cover the rehearsal header.
    /// </summary>
    NotProven = 2,

    /// <summary>
    /// The application does not allow rehearsal switching.
    /// </summary>
    SwitchingNotAllowed = 3,

    /// <summary>
    /// The caller is not permitted to select the rehearsal: it does not satisfy the rehearsal's authorization policy, or the
    /// rehearsal declares no gate at all. Its wire form is <c>forbidden</c>.
    /// </summary>
    NotPermitted = 4,

    /// <summary>
    /// The rehearsal is not available to the caller: it holds none of the audiences the rehearsal is available for.
    /// </summary>
    NotAvailable = 5
}
