// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Aggregates;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Admits Uuid equality in command conditions as decision 0090 defines it, and reports what it refuses.
/// </summary>
internal static class UuidConditions
{
    /// <summary>
    /// Determines whether either operand is a Uuid.
    /// </summary>
    /// <param name="binary">The comparison.</param>
    /// <param name="model">Its semantic model.</param>
    /// <param name="bindings">The call-site bindings, if any.</param>
    /// <returns>Whether Uuid admission applies.</returns>
    internal static bool Applies(BinaryExpressionSyntax binary, SemanticModel model, ParameterBindings? bindings = null) =>
        UuidComparisonOperands.IsUuid(model.GetTypeInfo(binary.Left).Type) || UuidComparisonOperands.IsUuid(model.GetTypeInfo(binary.Right).Type) ||
        UuidComparisonOperands.IsUuid(UuidBoundOperand.Resolve(binary.Left, model, bindings)?.Type) || UuidComparisonOperands.IsUuid(UuidBoundOperand.Resolve(binary.Right, model, bindings)?.Type);

    /// <summary>
    /// Reads an admitted Uuid condition and reports a refused one.
    /// </summary>
    /// <param name="binary">The comparison.</param>
    /// <param name="comparison">The operator.</param>
    /// <param name="site">Where the comparison is read.</param>
    /// <returns>The condition with the property or read path on the left, or null.</returns>
    internal static ComparisonCondition? Read(BinaryExpressionSyntax binary, ComparisonKind comparison, UuidConditionSite site) =>
        Read((binary.Left, binary.Right), comparison, site, binary);

    /// <summary>Reads the Guid values boxed by Stage's static <c>object.Equals</c>.</summary>
    /// <param name="invocation">The rendered comparison.</param>
    /// <param name="comparison">The equality operator.</param>
    /// <param name="site">Where the predicate is read.</param>
    /// <param name="isProperty">Proves that a property access is stated at this site.</param>
    /// <returns>The condition, or null if the call or either operand is not admitted.</returns>
    internal static ComparisonCondition? ReadRendered(
        InvocationExpressionSyntax invocation,
        ComparisonKind comparison,
        UuidConditionSite site,
        Func<ExpressionSyntax, SemanticModel, bool> isProperty) =>
        ObjectEqualsOperands(invocation, site.Model) is { } operands &&
        RenderedOperand(operands.Left, site.Model, isProperty) is { } first &&
        RenderedOperand(operands.Right, site.Model, isProperty) is { } second
            ? Read((first, second), comparison, site, invocation) : null;

    /// <summary>Admits the operands of a proven Uuid comparison.</summary>
    /// <param name="operands">The operands before any concept unwrapping.</param>
    /// <param name="comparison">The equality operator.</param>
    /// <param name="site">Where the operands are read.</param>
    /// <param name="diagnosticExpression">The expression to name in diagnostics.</param>
    /// <returns>The comparison, or null if not admitted.</returns>
    internal static ComparisonCondition? Read((ExpressionSyntax Left, ExpressionSyntax Right) operands, ComparisonKind comparison, UuidConditionSite site, SyntaxNode diagnosticExpression)
    {
        var boundLeft = UuidBoundOperand.Resolve(operands.Left, site.Model, site.Bindings);
        var boundRight = UuidBoundOperand.Resolve(operands.Right, site.Model, site.Bindings);
        var left = Operand(boundLeft?.Value ?? new(operands.Left, site.Model), site);
        var right = Operand(boundRight?.Value ?? new(operands.Right, site.Model), site);
        var reason = Failure(boundLeft, boundRight, comparison) ?? Shape(left, right);
        if (reason is not null)
        {
            site.Diagnostics.Warning(ScreenplayDiagnosticCodes.UnmappableCommandProduction, $"The Uuid comparison on '{Named(left, right, diagnosticExpression)}' was left in code: {reason}", site.Location);

            return null;
        }

        return left.Path is not null ? new(left.Path, comparison, right.Source!) : new(right.Path!, comparison, left.Source!);
    }

    static (ExpressionSyntax Left, ExpressionSyntax Right)? ObjectEqualsOperands(InvocationExpressionSyntax invocation, SemanticModel model) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { IsStatic: true, ContainingType.SpecialType: SpecialType.System_Object } method &&
        string.Equals(method.Name, nameof(object.Equals), StringComparison.Ordinal) &&
        invocation.ArgumentList.Arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var left }, { NameColon: null, RefKindKeyword.RawKind: 0, Expression: var right }]
            ? (left, right) : null;

    static ExpressionSyntax? RenderedOperand(ExpressionSyntax expression, SemanticModel model, Func<ExpressionSyntax, SemanticModel, bool> isProperty)
    {
        if (!model.GetTypeInfo(expression).Type.Is("System.Guid"))
        {
            return null;
        }
        if (expression is InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { Token.Value: string } }] } &&
            UuidComparisonOperands.Literal(expression, model) is not null)
        {
            return expression;
        }
        return isProperty(expression, model) ? expression : ConceptReceiver(expression, model, isProperty);
    }

    static ExpressionSyntax? ConceptReceiver(ExpressionSyntax expression, SemanticModel model, Func<ExpressionSyntax, SemanticModel, bool> isProperty)
    {
        if (expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Value", Expression: var receiver } || !isProperty(receiver, model))
        {
            return null;
        }
        var conceptBase = model.GetTypeInfo(receiver).Type.FindBase(WellKnownTypeNames.ConceptAs);
        if (!IsGuidConcept(conceptBase))
        {
            return null;
        }

        var value = model.GetSymbolInfo(expression).Symbol as IPropertySymbol;
        return value is { IsVirtual: false, IsOverride: false, RefKind: RefKind.None, SetMethod: null or { IsInitOnly: true } } &&
            SymbolEqualityComparer.Default.Equals(value.ContainingType, conceptBase) ? receiver : null;
    }

    static bool IsGuidConcept(INamedTypeSymbol? conceptBase) =>
        conceptBase is { TypeArguments: [var underlying] } && underlying.Is("System.Guid") &&
        string.Equals(conceptBase.ContainingAssembly.Name, "Cratis.Fundamentals", StringComparison.Ordinal);

    static (string? Path, MappingSourceModel? Source, ExpressionSyntax Expression) Operand(BoundArgument argument, UuidConditionSite site)
    {
        var (expression, model) = argument;
        var path = site.CommandPath(expression, model) is { } command && !command.Contains('.', StringComparison.Ordinal) ? command : site.ReadPath?.Invoke(expression, model);

        return path is not null
            ? (path, new PropertyPathSource(path), expression)
            : (null, UuidComparisonOperands.Literal(MappingSourceReader.Unwrap(expression), model) is { } text ? new LiteralSource(text) : null, expression);
    }

    static string? Failure(UuidBoundOperand? left, UuidBoundOperand? right, ComparisonKind comparison)
    {
        if (left is null || right is null)
        {
            return "the operand's parameter binding is cyclic or exceeds the supported depth";
        }

        return comparison is not (ComparisonKind.Equal or ComparisonKind.NotEqual)
            ? "only == and != are admitted on Uuid values, not ordering"
            : OperandFailure(left, right) ?? ConceptFailure(left.Type, right.Type);
    }

    static string? OperandFailure(UuidBoundOperand left, UuidBoundOperand right)
    {
        if (left.HasNonTransparentCast || right.HasNonTransparentCast)
        {
            return "casts that change the operand type are not admitted in Uuid conditions";
        }
        if (!UuidComparisonOperands.IsUuid(left.Type) || !UuidComparisonOperands.IsUuid(right.Type))
        {
            return "a Uuid cannot be compared with a value of another type";
        }
        if (left.IsOptional || right.IsOptional)
        {
            return "optional operands are not admitted in command conditions";
        }

        return null;
    }

    static string? ConceptFailure(ITypeSymbol? first, ITypeSymbol? second) =>
        UuidComparisonOperands.Concept(first) is { } a && UuidComparisonOperands.Concept(second) is { } b && !SymbolEqualityComparer.Default.Equals(a, b)
            ? "different Uuid concepts or identities cannot be compared; compare values of the same concept" : null;

    static string? Shape(
        (string? Path, MappingSourceModel? Source, ExpressionSyntax Expression) left,
        (string? Path, MappingSourceModel? Source, ExpressionSyntax Expression) right)
    {
        if (left.Path is null && right.Path is null)
        {
            return "a comparison needs a command property or protected read path on one side";
        }

        var other = left.Path is null ? left : right;

        return other.Source is null ? UuidComparisonOperands.Refusal(MappingSourceReader.Unwrap(other.Expression)) : null;
    }

    static string Named(
        (string? Path, MappingSourceModel? Source, ExpressionSyntax Expression) left,
        (string? Path, MappingSourceModel? Source, ExpressionSyntax Expression) right,
        SyntaxNode diagnosticExpression) => left.Path ?? right.Path ?? diagnosticExpression.ToString();
}
