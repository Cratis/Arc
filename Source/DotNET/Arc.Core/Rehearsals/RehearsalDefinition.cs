// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents a rehearsal declared by the application, with the availability preset applied while a request runs in it.
/// </summary>
/// <param name="Name">The name of the rehearsal.</param>
/// <param name="Description">What the rehearsal is for.</param>
/// <param name="Grants">The audiences granted to every caller in the rehearsal, on top of the real grants.</param>
/// <param name="Suspends">The module, feature or slice paths, separated by '/', that are suspended in the rehearsal.</param>
/// <param name="Chronicle">How Chronicle treats the rehearsal.</param>
public record RehearsalDefinition(
    RehearsalName Name,
    string Description,
    IReadOnlyList<string> Grants,
    IReadOnlyList<string> Suspends,
    RehearsalChronicleSettings Chronicle)
{
    /// <summary>
    /// Gets the gates a caller passes to select the rehearsal: availability first, then authorization.
    /// </summary>
    /// <remarks>
    /// With no gate declared, nobody may select the rehearsal outside Development.
    /// </remarks>
    public RehearsalGates Access { get; init; } = RehearsalGates.None;

    /// <summary>
    /// Gets how far callers inside the rehearsal may override availability, and who may.
    /// </summary>
    public RehearsalOverrides Overrides { get; init; } = RehearsalOverrides.None;
}
