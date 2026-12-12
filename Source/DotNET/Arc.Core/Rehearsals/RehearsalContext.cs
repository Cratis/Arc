// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the rehearsal a request runs in and the availability overrides it may apply.
/// </summary>
/// <param name="Rehearsal">The declared rehearsal, or <see langword="null"/> for production.</param>
/// <param name="AvailabilityOverrides">The raw availability overrides of the caller, if any. They are decoded against the availability manifest.</param>
/// <param name="OverridePermission">How far the overrides may change availability.</param>
/// <param name="Trust">Why the context was accepted.</param>
public record RehearsalContext(
    RehearsalDefinition? Rehearsal,
    string? AvailabilityOverrides,
    AvailabilityOverridePermission OverridePermission,
    RehearsalTrust Trust)
{
    /// <summary>
    /// Gets the context of a request that runs in production with no overrides.
    /// </summary>
    public static RehearsalContext Production { get; } = new(null, null, AvailabilityOverridePermission.None, RehearsalTrust.Default);

    /// <summary>
    /// Gets the name of the rehearsal, or <see langword="null"/> for production.
    /// </summary>
    public RehearsalName? Name => Rehearsal?.Name;

    /// <summary>
    /// Gets a value indicating whether the request runs in production.
    /// </summary>
    public bool IsProduction => Rehearsal is null;

    /// <summary>
    /// Gets a value indicating whether the request runs in anything else than production without overrides.
    /// </summary>
    public bool IsNonDefault => Rehearsal is not null || (AvailabilityOverrides is not null && OverridePermission != AvailabilityOverridePermission.None);
}
