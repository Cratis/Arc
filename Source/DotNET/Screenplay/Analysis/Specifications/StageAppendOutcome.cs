// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Holds already-proved command values and complete event expectations from a Stage scenario.</summary>
/// <param name="Arguments">The literals proved at the command argument sites.</param>
/// <param name="Events">The complete ordered expectations.</param>
internal sealed record StageAppendOutcome(
    IReadOnlyDictionary<ExpressionSyntax, LiteralSource> Arguments,
    IReadOnlyList<StageAppendOutcome.Append> Events)
{
    /// <summary>Gets the literal proved for the exact use site.</summary>
    /// <param name="use">The argument expression.</param>
    /// <returns>The literal if proved at that site.</returns>
    internal LiteralSource? ValueAt(ExpressionSyntax use) =>
        Arguments.FirstOrDefault(argument => argument.Key.SyntaxTree == use.SyntaxTree && argument.Key.Span == use.Span).Value;

    /// <summary>Records each complete occurrence without copying its default source.</summary>
    /// <param name="draft">The scenario being recovered.</param>
    internal void ReadOutcome(SpecificationDraft draft)
    {
        foreach (var append in Events)
        {
            foreach (var value in append.Values)
            {
                draft.AddValue(value, append.Location);
            }
            draft.AddThen(new(append.Type.Name, SpecificationStateKind.Event, append.Values) { Route = append.Route }, append.Type, append.Location);
        }
    }

    /// <summary>One proved event at its append position.</summary>
    /// <param name="Type">The event type.</param>
    /// <param name="Values">The asserted payload.</param>
    /// <param name="Location">The location of an assertion proving the append.</param>
    /// <param name="Route">The asserted route, when explicit.</param>
    internal sealed record Append(INamedTypeSymbol Type, IReadOnlyList<PropertyMappingModel> Values, Location Location, SpecificationEventRouteModel? Route);
}
