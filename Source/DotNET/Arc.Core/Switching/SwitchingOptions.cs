// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents what an application lets its callers switch: the tenant, the rehearsal and availability overrides.
/// </summary>
/// <remarks>
/// Everything is off by default, so production is safe until the application opens a lock. Behind AuthProxy the operator
/// setting <c>Rehearsals:Selection:Enabled</c> must be open as well. A Development host is always open: tooling such as Lens
/// may select a rehearsal and send overrides directly. Bound from <c>Cratis:Arc:Switching</c>.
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

    /// <summary>
    /// Gets or sets the comma-separated roles a caller needs to select a rehearsal. Empty lets every authenticated caller select one.
    /// </summary>
    public string? RehearsalRoles { get; set; }

    /// <summary>
    /// Gets or sets how far callers may override availability for their own requests. Defaults to <see cref="AvailabilityOverridePermission.None"/>.
    /// </summary>
    public AvailabilityOverridePermission OverridePermission { get; set; }

    /// <summary>
    /// Gets or sets the comma-separated roles a caller needs to be given <see cref="OverridePermission"/>. Empty gives it to every authenticated caller.
    /// </summary>
    public string? OverrideRoles { get; set; }
}
