// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents how Chronicle treats a rehearsal.
/// </summary>
/// <param name="AllowMerge">Whether the events of the rehearsal may be merged into production. Off by default; merging deletes the rehearsal.</param>
public record RehearsalChronicleSettings(bool AllowMerge)
{
    /// <summary>
    /// Gets the default settings: merging is not allowed.
    /// </summary>
    public static RehearsalChronicleSettings Default { get; } = new(false);
}
