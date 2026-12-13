// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents how far callers may override availability inside a rehearsal, and who may.
/// </summary>
/// <param name="Permission">How far a caller passing the <paramref name="Gates"/> may override availability.</param>
/// <param name="Gates">The <see cref="RehearsalGates"/> a caller passes to be given the <paramref name="Permission"/>.</param>
public record RehearsalOverrides(AvailabilityOverridePermission Permission, RehearsalGates Gates)
{
    /// <summary>
    /// Gets the overrides of a rehearsal that allows none: outside Development it runs as declared.
    /// </summary>
    public static RehearsalOverrides None { get; } = new(AvailabilityOverridePermission.None, RehearsalGates.None);
}
