// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Configuration;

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

    /// <summary>
    /// Gets or sets the comma-separated roles a caller needs, in addition to the gates a rehearsal declares, to select it.
    /// </summary>
    /// <remarks>
    /// Kept for applications configured for 25.59 and earlier. Outside Development a caller must pass the rehearsal's own
    /// gates and hold one of these roles; the roles never open a rehearsal on their own. Empty adds no requirement.
    /// </remarks>
    [Obsolete("Declare who may select a rehearsal on the rehearsal with AvailableFor or Authorize.")]
    public string? RehearsalRoles { get; set; }

    /// <summary>
    /// Gets or sets how far callers could override availability in 25.59 and earlier.
    /// </summary>
    /// <remarks>
    /// No longer grants anything: overrides are declared per rehearsal with <c>AllowsOverrides</c>. A value other than
    /// <see cref="AvailabilityOverridePermission.None"/> is reported at startup.
    /// </remarks>
    [Obsolete("Declare overrides on the rehearsal with AllowsOverrides. This setting grants nothing.")]
    public AvailabilityOverridePermission OverridePermission { get; set; }

    /// <summary>
    /// Gets or sets the comma-separated roles that were needed for <see cref="OverridePermission"/> in 25.59 and earlier.
    /// </summary>
    /// <remarks>No longer grants anything. A value is reported at startup.</remarks>
    [Obsolete("Declare overrides on the rehearsal with AllowsOverrides. This setting grants nothing.")]
    public string? OverrideRoles { get; set; }

    /// <summary>
    /// Gets a value indicating whether the configured <see cref="OverridePermission"/> names no permission. It is reported at startup instead of failing it.
    /// </summary>
    internal bool HasUnreadableOverridePermission { get; private set; }

    /// <summary>
    /// Reads the configured <see cref="OverridePermission"/> text, keeping text that names no permission for the startup report.
    /// </summary>
    /// <param name="section">The configuration section of the setting.</param>
    /// <remarks>A section with child keys is not a scalar value and names no permission.</remarks>
    internal void ReadLegacyOverridePermission(IConfigurationSection section)
    {
        if (section.GetChildren().Any())
        {
            HasUnreadableOverridePermission = true;
            return;
        }

        ReadLegacyOverridePermission(section.Value);
    }

    /// <summary>
    /// Reads the configured <see cref="OverridePermission"/> text, keeping text that names no permission for the startup report.
    /// </summary>
    /// <param name="value">The configured text.</param>
    internal void ReadLegacyOverridePermission(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

#pragma warning disable CS0618 // Binds the setting kept for 25.59 configuration
        if (Enum.TryParse<AvailabilityOverridePermission>(value, ignoreCase: true, out var permission) && Enum.IsDefined(permission))
        {
            OverridePermission = permission;
            return;
        }
#pragma warning restore CS0618

        HasUnreadableOverridePermission = true;
    }
}
