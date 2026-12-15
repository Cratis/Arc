// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// The request headers that select a rehearsal and carry availability overrides.
/// </summary>
/// <remarks>
/// Behind AuthProxy, Arc accepts these headers only when the forwarded identity proof covers them (proof version v3).
/// <see cref="Branch"/> is never accepted from a caller.
/// </remarks>
public static class RehearsalHeaders
{
    /// <summary>
    /// The header that selects the rehearsal a request runs in. Absent means production.
    /// </summary>
    public const string Rehearsal = "x-cratis-rehearsal";

    /// <summary>
    /// The header with which a client states the rehearsal its page loaded in: a rehearsal name, or <see cref="RehearsalWireForms.Production"/>.
    /// It never selects a rehearsal. When it is present and differs from the rehearsal the request runs in, the request is refused with 409.
    /// </summary>
    public const string ExpectedRehearsal = "x-cratis-expected-rehearsal";

    /// <summary>
    /// The header naming an application branch. Never selectable from outside; Arc ignores it from callers.
    /// </summary>
    public const string Branch = "x-cratis-branch";

    /// <summary>
    /// The header carrying the availability overrides of the caller, encoded as <c>v1.&lt;manifestVersion&gt;.&lt;bits&gt;</c>.
    /// </summary>
    public const string AvailabilityOverrides = "x-cratis-availability-overrides";

    /// <summary>
    /// The header AuthProxy writes with the override permission it confirmed: <c>none</c>, <c>narrow</c> or <c>widen</c>.
    /// </summary>
    public const string AvailabilityOverridePermission = "x-cratis-availability-override-permission";
}
