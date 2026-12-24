// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Applies the marked-value setting to scenarios before they are turned into documents or facts.
/// </summary>
/// <param name="models">The application context, including the marked-value setting.</param>
internal sealed class SpecificationMarkedValues(SemanticModels models)
{
    /// <summary>Refusals that live with a recovered response, without changing its public model.</summary>
    static readonly ConditionalWeakTable<SpecificationReturnModel, string> _responseRefusals = new();

    readonly ProtectedExpressions _expressions = new(models);

    /// <summary>Gets whether scenarios that state marked values should be omitted.</summary>
    internal bool LeavesOut => models.MarkedScenarioValues == MarkedScenarioValues.LeaveOut;

    /// <summary>Describes a refusal without repeating the marked value.</summary>
    /// <param name="name">The property or type that would hold the value.</param>
    /// <returns>The refusal reason.</returns>
    internal static string Reason(string name) => $"it states '{name}' with a value that is marked as personal or secret data";

    /// <summary>Applies the existing refusal of marked UUID fixtures unless the caller opts in.</summary>
    /// <param name="marked">Whether the fixture states a marked UUID.</param>
    /// <param name="models">The application context.</param>
    /// <returns>Whether to refuse the value.</returns>
    internal static bool RefusesUuid(bool marked, SemanticModels models) => marked && models.MarkedScenarioValues != MarkedScenarioValues.Keep;

    /// <summary>Records the reason a recovered response cannot be stated.</summary>
    /// <param name="response">The recovered response.</param>
    /// <param name="refusal">The policy reason with no value.</param>
    internal static void RecordRefusal(SpecificationReturnModel response, string refusal) => _responseRefusals.Add(response, refusal);

    /// <summary>Checks whether a property holds marked values.</summary>
    /// <param name="property">The property that holds a fixture.</param>
    /// <returns>Whether the property or its type marks the value.</returns>
    internal bool Protects(IPropertySymbol property) => models.ProtectedConcepts.Protects(property);

    /// <summary>Checks whether a type carries marked values.</summary>
    /// <param name="type">The type holding the fixture.</param>
    /// <returns>Whether the type marks its value.</returns>
    internal bool Protects(ITypeSymbol? type) => type is not null && UnderlyingTypes.Of(type) is INamedTypeSymbol named && models.ProtectedConcepts.Contains(named);

    /// <summary>Checks whether an expression states a marked value.</summary>
    /// <param name="expression">The authored value expression.</param>
    /// <param name="model">The semantic model for the expression.</param>
    /// <returns>Whether the expression states a marked value.</returns>
    internal bool States(ExpressionSyntax expression, SemanticModel model) => _expressions.States(expression, model);

    /// <summary>Gets the policy refusal for a stated value.</summary>
    /// <param name="name">The property or type to name in the refusal.</param>
    /// <param name="expression">The authored value expression.</param>
    /// <param name="model">The semantic model for the expression.</param>
    /// <param name="type">The type receiving the value, if known.</param>
    /// <param name="property">The property receiving the value, if known.</param>
    /// <returns>The refusal, if the value is marked and the policy leaves it out.</returns>
    internal string? Refusal(string name, ExpressionSyntax expression, SemanticModel model, ITypeSymbol? type = null, IPropertySymbol? property = null) =>
        LeavesOut && ((property is not null && Protects(property)) || Protects(type) || States(expression, model)) ? Reason(name) : null;

    /// <summary>Refuses a recovered scenario if any of its stated values is marked.</summary>
    /// <param name="draft">The scenario and its source evidence.</param>
    internal void Check(SpecificationDraft draft)
    {
        if (!LeavesOut || draft.Unreadable is not null)
        {
            return;
        }

        if (draft.Returns is { } response && _responseRefusals.TryGetValue(response, out var refusal))
        {
            draft.CannotRead(refusal);
            return;
        }

        var locations = draft.GetValueEvidence();
        foreach (var (state, evidence) in draft.GetStateEvidence())
        {
            if (MarkedProperty(evidence.Artifact.DeclaredProperties(), state.Values, locations, evidence.Source) is { } property)
            {
                draft.CannotRead(Reason($"{evidence.Artifact.Name}.{property}"));
                return;
            }
        }
    }

    /// <summary>Gets the refusal for a query's expected read model.</summary>
    /// <param name="readModel">The application's read model.</param>
    /// <param name="properties">The application's result properties.</param>
    /// <param name="values">The values the scenario expects.</param>
    /// <param name="draft">The draft with the source of the expected values.</param>
    /// <returns>The reason to leave out the scenario, if it states a marked result.</returns>
    internal string? ResultRefusal(INamedTypeSymbol readModel, IEnumerable<IPropertySymbol> properties, IEnumerable<PropertyMappingModel> values, SpecificationDraft draft) =>
        LeavesOut && MarkedProperty(properties, values, draft.GetValueEvidence(), null) is { } property
            ? Reason($"{readModel.Name}.{property}")
            : null;

    /// <summary>Checks whether the source of a fixture states a marked value.</summary>
    /// <param name="source">The location of the fixture.</param>
    /// <returns>Whether the fixture source states a marked value.</returns>
    internal bool States(Location source) => source.SourceTree is { } tree && models.For(tree) is { } model &&
        tree.GetRoot().FindNode(source.SourceSpan, getInnermostNodeForTie: true).DescendantNodesAndSelf()
            .OfType<ExpressionSyntax>().Any(expression => States(expression, model));

    string? MarkedProperty(
        IEnumerable<IPropertySymbol> properties,
        IEnumerable<PropertyMappingModel> values,
        IReadOnlyDictionary<PropertyMappingModel, Location> locations,
        Location? fallback)
    {
        foreach (var value in values)
        {
            var property = properties.FirstOrDefault(candidate => candidate.Name == value.Property);
            var source = locations.GetValueOrDefault(value) ?? fallback;
            if ((property is not null && Protects(property)) || (source is not null && States(source)))
            {
                return value.Property;
            }
        }

        return null;
    }
}
