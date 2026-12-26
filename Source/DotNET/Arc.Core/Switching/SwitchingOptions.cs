// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents what an application lets its callers switch: the tenant and the rehearsal.
/// </summary>
/// <remarks>
/// Everything is off by default, so production is safe until the application opens a lock. Behind AuthProxy the operator
/// setting <c>Rehearsals:Selection:Enabled</c> must be open as well. Who may select a rehearsal, and who may override
/// availability inside it, is declared on the rehearsal itself (<c>AvailableFor</c>, <c>Authorize</c>, <c>AllowsOverrides</c>).
/// A Development host is always open: tooling such as Lens may select a rehearsal and send overrides directly. Bound from
/// <c>Cratis:Arc:Switching</c>.
/// </remarks>
public class SwitchingOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether callers may switch between the tenants they belong to.
    /// </summary>
    public bool AllowTenantSwitching { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether callers may select a declared rehearsal.
    /// </summary>
    public bool AllowRehearsalSwitching { get; set; }
}
