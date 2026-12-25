// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Generation;

/// <summary>
/// Represents one complete scenario contribution awaiting exact shared placement.
/// </summary>
/// <param name="PlacementRequests">The exact artifact placement requests.</param>
/// <param name="Facts">The scenario facts staged atomically.</param>
internal sealed record ArcSpecificationFactCandidate(
    IReadOnlyList<DotNetSourcePlacementRequest> PlacementRequests,
    IReadOnlyList<GenerationFact> Facts)
{
    /// <summary>
    /// Gets the given events of a read-model scenario that state a source, whose producing commands are still to be proven.
    /// </summary>
    public IReadOnlyList<(ArtifactKey Key, INamedTypeSymbol Type)> SourcedGivenEvents { get; init; } = [];

    /// <summary>
    /// Gets the factory for source evidence about those producing commands.
    /// </summary>
    public ArcSpecificationEvidence? SourceEvidence { get; init; }
}
