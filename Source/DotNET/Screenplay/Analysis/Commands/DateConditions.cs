// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Admits only direct, required command inputs and deterministic literals in chronological conditions.
/// </summary>
internal static class DateConditions
{
    /// <summary>
    /// Determines whether either operand has a date primitive.
    /// </summary>
    /// <param name="binary">The comparison.</param>
    /// <param name="model">Its semantic model.</param>
    /// <returns>Whether date admission applies.</returns>
    internal static bool Applies(BinaryExpressionSyntax binary, SemanticModel model) =>
        DateComparisonOperands.Primitive(model.GetTypeInfo(binary.Left).Type) is not null ||
        DateComparisonOperands.Primitive(model.GetTypeInfo(binary.Right).Type) is not null;

    /// <summary>
    /// Reads an admitted date condition and reports unsupported operands.
    /// </summary>
    /// <param name="binary">The comparison.</param>
    /// <param name="comparison">The operator.</param>
    /// <param name="site">Where the comparison is read.</param>
    /// <returns>The condition or null.</returns>
    internal static ComparisonCondition? Read(BinaryExpressionSyntax binary, ComparisonKind comparison, DateConditionSite site) =>
        Read((binary.Left, binary.Right), comparison, site, binary);

    /// <summary>Reads a typed <c>date.CompareTo(date) op 0</c> predicate over snapshotted inputs.</summary>
    /// <param name="binary">The comparison with zero.</param>
    /// <param name="site">Where the comparison is read.</param>
    /// <returns>The condition, or null if the comparison is not admitted.</returns>
    internal static ComparisonCondition? ReadSnapshot(BinaryExpressionSyntax binary, DateConditionSite site)
    {
        if (ReadCompareTo(binary, site.Model) is { } operands && AreSnapshots(operands.Left, operands.Right, site.Model))
        {
            return Read((operands.Left, operands.Right), operands.Comparison, site, binary);
        }

        return null;
    }

    /// <summary>Matches a framework date comparison against literal zero, without assuming an operand origin.</summary>
    /// <param name="binary">The candidate comparison.</param>
    /// <param name="model">The semantic model.</param>
    /// <returns>The typed operands and operator, or null.</returns>
    internal static (ExpressionSyntax Left, ExpressionSyntax Right, ComparisonKind Comparison)? ReadCompareTo(BinaryExpressionSyntax binary, SemanticModel model)
    {
        if (ComparisonKinds.Of(binary.Kind()) is not { } comparison)
        {
            return null;
        }
        if (binary is not
            {
                Right: LiteralExpressionSyntax { Token.Value: 0 },
                Left: InvocationExpressionSyntax
                {
                    Expression: MemberAccessExpressionSyntax { Expression: var left },
                    ArgumentList.Arguments: [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var right }]
                } call
            } || !IsTypedCompareTo(call, (left, right), model))
        {
            return null;
        }

        return (left, right, comparison);
    }

    static bool AreSnapshots(ExpressionSyntax left, ExpressionSyntax right, SemanticModel model) =>
        IsSnapshot(left, model) && IsSnapshot(right, model);

    static bool IsTypedCompareTo(InvocationExpressionSyntax call, (ExpressionSyntax Left, ExpressionSyntax Right) operands, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: false, Parameters: [{ Type: var type }] } method &&
        string.Equals(method.Name, "CompareTo", StringComparison.Ordinal) &&
        IsFrameworkDate(type) && SymbolEqualityComparer.Default.Equals(type, method.ContainingType) &&
        HaveMatchingTypes(operands, model, type);

    static bool IsFrameworkDate(ITypeSymbol type) =>
        (type.Is("System.DateOnly") || type.Is("System.DateTimeOffset")) && type.Locations.All(location => !location.IsInSource);

    static bool HaveMatchingTypes((ExpressionSyntax Left, ExpressionSyntax Right) operands, SemanticModel model, ITypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(type, model.GetTypeInfo(operands.Left).Type) &&
        SymbolEqualityComparer.Default.Equals(type, model.GetTypeInfo(operands.Right).Type);

    static bool IsSnapshot(ExpressionSyntax expression, SemanticModel model) =>
        ConditionReader.IsSnapshotProperty(expression, model) ||
        (expression is ObjectCreationExpressionSyntax && DateComparisonOperands.Literal(expression, model) is not null);

    static ComparisonCondition? Read((ExpressionSyntax Left, ExpressionSyntax Right) operands, ComparisonKind comparison, DateConditionSite site, SyntaxNode diagnosticExpression)
    {
        var (leftOperand, rightOperand) = operands;
        var model = site.Model;
        var left = MappingSourceReader.ReadPath(leftOperand, model, site.Owner, site.Bindings);
        var right = MappingSourceReader.ReadPath(rightOperand, model, site.Owner, site.Bindings);
        var sources = new MappingSourceReader(site.Diagnostics);
        var operandExpression = left is not null ? rightOperand : leftOperand;
        var operand = DateOperand(operandExpression, model) ?? sources.Read(operandExpression, model, site.Owner, site.Location, site.Bindings);
        var reason = Failure(operands, model, (left, right)) ?? (operand is LiteralSource { Value: string } or PropertyPathSource ? null :
            DateComparisonOperands.Refusal(MappingSourceReader.Unwrap(operandExpression), model, true));
        if (reason is not null)
        {
            site.Diagnostics.Warning(ScreenplayDiagnosticCodes.UnmappableCommandProduction, $"The date comparison on '{left ?? right ?? diagnosticExpression.ToString()}' was left in code: {reason}", site.Location);

            return null;
        }

        if (DateComparisonOperands.Primitive(model.GetTypeInfo(leftOperand).Type) == ScreenplayPrimitive.DateTime)
        {
            new[] { left, right }.OfType<string>().ToList().ForEach(property => DateComparisonOperands.ReportInputBinding(property, site.Location, site.Diagnostics));
        }

        return left is not null ? new(left, comparison, operand!) : new(right!, ComparisonKinds.Mirrored(comparison), operand!);
    }

    static LiteralSource? DateOperand(ExpressionSyntax expression, SemanticModel model) =>
        DateComparisonOperands.Literal(expression, model) is { } date ? new LiteralSource(date) : null;

    static string? ConversionFailure(ExpressionSyntax left, ExpressionSyntax right, SemanticModel model) =>
        ValuePreservingConversions.Preserves(left, model) && ValuePreservingConversions.Preserves(right, model)
            ? null : "user-defined operand conversions must forward the date value unchanged";

    static string? Failure((ExpressionSyntax Left, ExpressionSyntax Right) operands, SemanticModel model, (string? Left, string? Right) paths) =>
        ConversionFailure(operands.Left, operands.Right, model) ?? PropertyFailure(operands, model, paths);

    static string? PropertyFailure((ExpressionSyntax Left, ExpressionSyntax Right) operands, SemanticModel model, (string? Left, string? Right) paths)
    {
        var first = model.GetTypeInfo(operands.Left).Type;
        var second = model.GetTypeInfo(operands.Right).Type;
        if (DateComparisonOperands.Primitive(first) != DateComparisonOperands.Primitive(second))
        {
            return "Date and DateTime operands cannot be mixed";
        }
        if (DateComparisonOperands.IsOptional(first) || DateComparisonOperands.IsOptional(second))
        {
            return "optional operands are not admitted in command conditions";
        }

        var (left, right) = paths;
        return (left is null && right is null) || left?.Contains('.', StringComparison.Ordinal) == true || right?.Contains('.', StringComparison.Ordinal) == true
            ? "date conditions require a direct command property, not a context, concept or read path" : null;
    }
}
