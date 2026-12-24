// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Finds a base context whose starting state cannot be read because its source is not analyzed.</summary>
/// <param name="models">The models of the analyzed source.</param>
internal sealed class UnreadBaseContext(SemanticModels models)
{
    static readonly string[] _frameworkBases =
    [
        WellKnownTypeNames.Specification,
        WellKnownTypeNames.IntegrationSpecification,
        WellKnownTypeNames.IntegrationSpecificationWithStartup,
        WellKnownTypeNames.IntegrationGiven,
        WellKnownTypeNames.ChronicleOrleansFixture,
        WellKnownTypeNames.ChronicleClientFixture,
        WellKnownTypeNames.ChronicleClientFixtureWithStartup
    ];

    /// <summary>Rejects a scenario inheriting from a type without analyzed source, keeping any reason already found.</summary>
    /// <param name="steps">The type the scenario's steps are written on.</param>
    /// <param name="draft">The scenario collected so far.</param>
    /// <remarks>
    /// The type itself is judged rather than what it declares, because a reference assembly may leave out a private
    /// setup method. A framework base ends the walk: it seeds nothing, and neither does what it derives from.
    /// </remarks>
    public void Reject(INamedTypeSymbol steps, SpecificationDraft draft)
    {
        var unread = SpecificationMembers.ChainOf(steps)
            .Reverse()
            .TakeWhile(type => !_frameworkBases.Contains(type.FullMetadataName(), StringComparer.Ordinal))
            .FirstOrDefault(type => !HasSource(type));
        if (unread is not null)
        {
            draft.CannotReadStartingState(
                $"it inherits from '{unread.OriginalDefinition.ToDisplayString()}', whose source is not part of the analysis, so Arc cannot tell what starting state it sets up");
        }
    }

    bool HasSource(INamedTypeSymbol type) =>
        models.SourceOf(type.OriginalDefinition).DeclaringSyntaxReferences.Any(_ => models.For(_.SyntaxTree) is not null);
}
