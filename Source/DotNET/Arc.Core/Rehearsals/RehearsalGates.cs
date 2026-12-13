// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the gates a caller passes to be let in: availability first, then authorization.
/// </summary>
/// <param name="Availability">The availability gates, all of which must hold. The caller's audiences are evaluated as in production.</param>
/// <param name="Policy">The name of the authorization policy the caller must satisfy, if any.</param>
public record RehearsalGates(IReadOnlyList<RehearsalAvailabilityGate> Availability, string? Policy)
{
    /// <summary>
    /// Gets the gates that declare nothing: nobody passes them outside Development.
    /// </summary>
    public static RehearsalGates None { get; } = new([], null);

    /// <summary>
    /// Gets a value indicating whether any gate is declared.
    /// </summary>
    public bool IsDeclared => Availability.Count > 0 || Policy is not null;
}
