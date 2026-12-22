// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Represents the exact source artifact and location establishing one specification state step.
/// </summary>
/// <param name="Artifact">The exact event, read model, or command symbol.</param>
/// <param name="Source">The exact authored step location.</param>
internal sealed record SpecificationStateEvidence(ITypeSymbol Artifact, Location Source)
{
    /// <summary>
    /// Gets why the occurrence identity the step states is missing from its model, or null when nothing is known to be missing.
    /// </summary>
    public string? LostIdentity { get; init; }

    /// <summary>
    /// Gets the literal event source the step states that its model does not carry, as evidence for the neutral facts.
    /// </summary>
    /// <remarks>The document generator does not read this.</remarks>
    public LiteralSource? EventSource { get; init; }
}
