// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads a collection fixture only when every element has an exact literal value.
/// </summary>
static class SpecificationCollections
{
    static readonly HashSet<string> _orderPreservingTargets = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.List`1",
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.ICollection`1",
        "System.Collections.Generic.IList`1"
    };

    /// <summary>
    /// Reads the complete ordered collection, or nothing when any element cannot be stated.
    /// </summary>
    /// <param name="expression">The collection expression.</param>
    /// <param name="model">The semantic model resolving the expression.</param>
    /// <param name="property">The declared collection property.</param>
    /// <param name="sources">The scalar literal reader.</param>
    /// <param name="reason">Why an applied conversion cannot be stated faithfully.</param>
    /// <param name="models">The models of every analyzed project, or null for a single-compilation reading.</param>
    /// <returns>The collection literal, or null when it cannot be read in full.</returns>
    internal static LiteralSource? Read(ExpressionSyntax expression, SemanticModel model, IPropertySymbol property, MappingSourceReader sources, out string? reason, SemanticModels? models = null)
    {
        reason = null;
        if (CollectionElements.ElementOf(property.Type) is not { } elementType ||
            Elements(MappingSourceReader.Unwrap(expression), model) is not { } elements)
        {
            return null;
        }

        var values = new List<object?>();
        foreach (var element in elements)
        {
            if (!ValuePreservingConversions.Preserves(element, model, models, trustFrameworkMetadata: true))
            {
                reason = "a collection element has a user-defined conversion that cannot be proven to forward its backing value unchanged";
                return null;
            }

            var constant = model.GetConstantValue(MappingSourceReader.Unwrap(element));
            if (constant is { HasValue: true, Value: not null } && StatableValues.TryState(elementType, constant.Value, out var value))
            {
                values.Add(value);
                continue;
            }

            if (ReadConstructedElement(element, out reason) is not { } constructed)
            {
                return null;
            }

            values.Add(constructed);
        }

        return new(values.ToArray());

        object? ReadConstructedElement(ExpressionSyntax element, out string? refusal)
        {
            refusal = null;
            if (element is not BaseObjectCreationExpressionSyntax || sources.ReadQueryLiteral(element, model, elementType, elementType) is not { Value: not null } concept)
            {
                return null;
            }

            if (!UuidComparisonOperands.IsUuid(elementType))
            {
                return concept.Value;
            }

            var (uuid, isProtected) = SpecificationUuidValues.Read(element, property, elementType, model, models ??= new SemanticModels([model.Compilation]));
            if (SpecificationMarkedValues.RefusesUuid(isProtected, models))
            {
                refusal = "a collection element with a UUID that is marked as personal or secret data";
                return null;
            }

            return uuid;
        }
    }

    static IEnumerable<ExpressionSyntax>? Elements(ExpressionSyntax expression, SemanticModel model) => expression switch
    {
        CollectionExpressionSyntax collection when collection.Elements.All(element => element is ExpressionElementSyntax) && PreservesOrder(model.GetTypeInfo(collection).ConvertedType) =>
            collection.Elements.Cast<ExpressionElementSyntax>().Select(element => element.Expression),
        ImplicitArrayCreationExpressionSyntax array => array.Initializer.Expressions,
        ArrayCreationExpressionSyntax { Type.RankSpecifiers: [var rank], Initializer: { } initializer } when rank.Rank == 1 => initializer.Expressions,
        BaseObjectCreationExpressionSyntax creation when IsListConstruction(creation, model) => creation.Initializer?.Expressions ?? [],
        InvocationExpressionSyntax invocation when IsArrayEmpty(invocation, model) => [],
        _ => null
    };

    /// <summary>
    /// Determines whether a collection expression's target keeps every authored element in order, as an array or a list does.
    /// </summary>
    /// <param name="target">The type the collection expression is converted to.</param>
    /// <returns>True for an array, a list or an interface the compiler fills with one; false for sets, sorted or custom collections.</returns>
    static bool PreservesOrder(ITypeSymbol? target) => target switch
    {
        IArrayTypeSymbol { Rank: 1 } => true,
        INamedTypeSymbol named => _orderPreservingTargets.Contains(named.OriginalDefinition.FullMetadataName()),
        _ => false
    };

    static bool IsListConstruction(BaseObjectCreationExpressionSyntax creation, SemanticModel model) =>
        (creation.ArgumentList?.Arguments.Count ?? 0) == 0 &&
        model.GetTypeInfo(creation).Type is INamedTypeSymbol named &&
        named.OriginalDefinition.FullMetadataName() == "System.Collections.Generic.List`1";

    static bool IsArrayEmpty(InvocationExpressionSyntax invocation, SemanticModel model) =>
        invocation.ArgumentList.Arguments.Count == 0 &&
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: true, Arity: 1, Parameters.Length: 0 } method &&
        string.Equals(method.Name, "Empty", StringComparison.Ordinal) &&
        method.ContainingType.SpecialType == SpecialType.System_Array;
}
