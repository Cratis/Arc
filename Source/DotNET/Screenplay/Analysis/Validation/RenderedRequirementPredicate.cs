// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Validation;

/// <summary>Reads Stage-rendered date and Uuid comparisons of required inputs of the validator's command.</summary>
/// <param name="input">The actual command parameter declared by the predicate.</param>
/// <param name="model">The source semantic model.</param>
/// <param name="location">The diagnostic location.</param>
/// <param name="diagnostics">The diagnostic collector.</param>
internal sealed class RenderedRequirementPredicate(IParameterSymbol input, SemanticModel model, string location, ScreenplayDiagnostics diagnostics)
{
    /// <summary>Reads a supported property-to-property comparison.</summary>
    /// <param name="expression">The predicate expression inside its outer parentheses.</param>
    /// <returns>The comparison, or null when the predicate is not exact.</returns>
    internal ComparisonCondition? Read(ExpressionSyntax expression) => expression switch
    {
        BinaryExpressionSyntax binary => Date(binary),
        InvocationExpressionSyntax equality => Uuid(equality, ComparisonKind.Equal),
        PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression, Operand: InvocationExpressionSyntax equality } => Uuid(equality, ComparisonKind.NotEqual),
        _ => null
    };

    ComparisonCondition? Date(BinaryExpressionSyntax binary)
    {
        if (DateConditions.ReadCompareTo(binary, model) is not { } operands || Properties(operands.Left, operands.Right) is not { } properties)
        {
            return null;
        }

        if (model.GetTypeInfo(operands.Left).Type.Is("System.DateTimeOffset"))
        {
            DateComparisonOperands.ReportInputBinding(properties.Left.Symbol.Name, location, diagnostics);
            DateComparisonOperands.ReportInputBinding(properties.Right.Symbol.Name, location, diagnostics);
        }

        return new(properties.Left.Symbol.Name, operands.Comparison, new PropertyPathSource(properties.Right.Symbol.Name));
    }

    ComparisonCondition? Uuid(InvocationExpressionSyntax equality, ComparisonKind comparison)
    {
        if (!IsObjectEquals(equality) || UuidProperties(equality.ArgumentList.Arguments) is not { } properties)
        {
            return null;
        }

        var site = new UuidConditionSite(model, location, diagnostics, (expression, _) => DirectProperty(expression)?.Name, null);
        return UuidConditions.Read((properties.Left.Expression, properties.Right.Expression), comparison, site, equality);
    }

    bool IsObjectEquals(InvocationExpressionSyntax call) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true, ContainingType.SpecialType: SpecialType.System_Object } method &&
        string.Equals(method.Name, nameof(object.Equals), StringComparison.Ordinal);

    (Operand Left, Operand Right)? UuidProperties(SeparatedSyntaxList<ArgumentSyntax> arguments) =>
        arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var first }, { NameColon: null, RefKindKeyword.RawKind: 0, Expression: var second }] &&
        IsFrameworkGuid(first) && IsFrameworkGuid(second) ? Properties(first, second) : null;

    (Operand Left, Operand Right)? Properties(ExpressionSyntax first, ExpressionSyntax second) =>
        Property(first) is { } left && Property(second) is { } right ? (left, right) : null;

    bool IsFrameworkGuid(ExpressionSyntax expression) => model.GetTypeInfo(expression).Type is { } type &&
        type.Is("System.Guid") && type.Locations.All(location => !location.IsInSource);

    Operand? Property(ExpressionSyntax expression)
    {
        if (DirectProperty(expression) is { } direct)
        {
            return new(expression, direct);
        }

        return expression is MemberAccessExpressionSyntax { Expression: var receiver } member &&
            string.Equals(member.Name.Identifier.ValueText, "Value", StringComparison.Ordinal) &&
            DirectProperty(receiver) is { } property && IsConceptValue(expression, property.Type) ? new(receiver, property) : null;
    }

    IPropertySymbol? DirectProperty(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } &&
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, input) &&
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol property &&
        SymbolEqualityComparer.Default.Equals(property.ContainingType, input.Type) &&
        !DateComparisonOperands.IsOptional(property.Type) && ConditionReader.IsStoredSnapshot(property) ? property : null;

    bool IsConceptValue(ExpressionSyntax expression, ITypeSymbol type) =>
        type.FindBase(WellKnownTypeNames.ConceptAs) is { } concept && string.Equals(concept.ContainingAssembly.Name, "Cratis.Fundamentals", StringComparison.Ordinal) &&
        model.GetSymbolInfo(expression).Symbol is IPropertySymbol { IsStatic: false, IsVirtual: false, IsOverride: false, RefKind: RefKind.None, SetMethod: null or { IsInitOnly: true } } value &&
        SymbolEqualityComparer.Default.Equals(value.ContainingType, concept);

    sealed record Operand(ExpressionSyntax Expression, IPropertySymbol Symbol);
}
