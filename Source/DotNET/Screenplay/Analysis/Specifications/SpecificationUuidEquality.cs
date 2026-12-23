// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Proves that an event predicate compares the UUID the document will state.
/// </summary>
internal static class SpecificationUuidEquality
{
    /// <summary>
    /// Checks the conversions and selected equality operator on a direct event-property comparison.
    /// </summary>
    /// <param name="equality">The bound comparison.</param>
    /// <param name="member">The original event-property operand.</param>
    /// <param name="value">The original fixture operand.</param>
    /// <param name="property">The event property.</param>
    /// <param name="model">The model binding the comparison.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>True if the comparison of the UUID values can be proven.</returns>
    internal static bool ComparesUuid(
        BinaryExpressionSyntax equality,
        ExpressionSyntax member,
        ExpressionSyntax value,
        IPropertySymbol property,
        SemanticModel model,
        SemanticModels models)
    {
        if (model.GetOperation(equality) is not IBinaryOperation { OperatorMethod: { Name: "op_Equality", Parameters: [var left, var right] } method } ||
            !ValuePreservingConversions.Preserves(member, model, models, trustFrameworkMetadata: true) ||
            !ValuePreservingConversions.Preserves(value, model, models, trustFrameworkMetadata: true))
        {
            return false;
        }

        if (method.ContainingType.Is("System.Guid"))
        {
            return true;
        }

        return UuidComparisonOperands.Concept(property.Type) is INamedTypeSymbol concept &&
            IsSameType(left.Type, concept) && IsSameType(right.Type, concept) &&
            (Constructs(value, concept, model) || ConvertsGuidTo(value, concept, model)) &&
            !HasAuthoredEquality(concept, models);
    }

    /// <summary>
    /// Determines whether comparing two values of a concept runs equality written by the application.
    /// </summary>
    /// <param name="concept">The compared concept.</param>
    /// <param name="models">The models of every analyzed project.</param>
    /// <returns>True when the comparison does not have to compare the backing value.</returns>
    internal static bool HasAuthoredEquality(INamedTypeSymbol concept, SemanticModels models)
    {
        for (var type = models.SourceOf(concept); type is not null; type = type.BaseType is { } parent ? models.SourceOf(parent) : null)
        {
            if (type.GetMembers().OfType<IMethodSymbol>().Any(method => IsEquals(method) && !method.IsImplicitlyDeclared && method.DeclaringSyntaxReferences.Length > 0))
            {
                return true;
            }
        }

        return false;
    }

    static bool IsEquals(IMethodSymbol method) =>
        method.Name == "Equals" || method.ExplicitInterfaceImplementations.Any(implemented => implemented.Name == "Equals");

    static bool Constructs(ExpressionSyntax value, INamedTypeSymbol concept, SemanticModel model) =>
        MappingSourceReader.Unwrap(value) is ObjectCreationExpressionSyntax creation && IsSameType(model.GetTypeInfo(creation).Type, concept);

    static bool ConvertsGuidTo(ExpressionSyntax value, INamedTypeSymbol concept, SemanticModel model) =>
        UnwrapParentheses(value) is CastExpressionSyntax cast &&
        model.GetTypeInfo(MappingSourceReader.Unwrap(cast.Expression)).Type.Is("System.Guid") &&
        model.GetOperation(cast) is IConversionOperation { OperatorMethod: { } conversion } &&
        IsSameType(conversion.ReturnType, concept);

    static ExpressionSyntax UnwrapParentheses(ExpressionSyntax value) => value is ParenthesizedExpressionSyntax parentheses
        ? UnwrapParentheses(parentheses.Expression)
        : value;

    static bool IsSameType(ITypeSymbol? left, ITypeSymbol right) => SymbolEqualityComparer.Default.Equals(left, right);
}
