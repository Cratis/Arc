// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Reactors;

/// <summary>
/// Reads the guard Stage puts in front of a reaction: <c>if (cond) return null;</c> or <c>if (!(cond)) return null;</c>.
/// </summary>
/// <remarks>
/// Only a pure guard is a condition: comparisons and bare booleans over unchanged properties of the triggering event
/// (read directly or through an unchanged alias local) against a constant of the same built-in type, combined with one
/// kind of logical operator. Dates, calls, null tests and anything else are code, so the reaction keeps its file.
/// </remarks>
internal static class ReactionGuards
{
    /// <summary>
    /// Determines whether a statement has the shape of a guard, whatever its condition says.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is an <see langword="if"/> without <see langword="else"/> that only returns <see langword="null"/>.</returns>
    internal static bool IsGuard(StatementSyntax statement) =>
        statement is IfStatementSyntax { Else: null } guard && ReturnsNull(guard.Statement);

    /// <summary>
    /// Reads the condition under which the reaction applies.
    /// </summary>
    /// <param name="guard">The guard statement.</param>
    /// <param name="model">The semantic model resolving the guard.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <returns>The condition under which the reaction runs, or <see langword="null"/> when the guard is code.</returns>
    internal static ConditionModel? Read(IfStatementSyntax guard, SemanticModel model, IParameterSymbol trigger)
    {
        var skipped = ReadCondition(guard.Condition, model, trigger);
        var condition = ConditionReader.Invert(skipped);

        return condition is not null && IsFlat(condition) ? condition : null;
    }

    /// <summary>
    /// Reads a condition that encloses the effects, rather than skipping them.
    /// </summary>
    /// <param name="expression">The enclosing condition.</param>
    /// <param name="model">The semantic model resolving the condition.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <returns>The non-inverted condition, or null when the condition is code.</returns>
    internal static ConditionModel? ReadConditional(ExpressionSyntax expression, SemanticModel model, IParameterSymbol trigger) =>
        ReadCondition(expression, model, trigger) is { } condition && IsFlat(condition) ? condition : null;

    static bool ReturnsNull(StatementSyntax statement) => statement switch
    {
        ReturnStatementSyntax { Expression: LiteralExpressionSyntax literal } => literal.IsKind(SyntaxKind.NullLiteralExpression),
        BlockSyntax { Statements: [var single] } => ReturnsNull(single),
        _ => false
    };

    /// <summary>
    /// Determines whether a condition survives a round trip: Screenplay prints no parentheses, so only one kind of operator in a left leaning tree does.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <returns>True when the condition is flat.</returns>
    static bool IsFlat(ConditionModel condition)
    {
        bool? isOr = null;

        return IsFlat(condition, ref isOr);
    }

    static bool IsFlat(ConditionModel condition, ref bool? isOr)
    {
        if (condition is not LogicalCondition logical)
        {
            return true;
        }
        var mixed = isOr is { } known && known != logical.IsOr;
        if (logical.Right is LogicalCondition || mixed)
        {
            return false;
        }
        isOr = logical.IsOr;

        return IsFlat(logical.Left, ref isOr);
    }

    static ConditionModel? ReadCondition(ExpressionSyntax expression, SemanticModel model, IParameterSymbol trigger)
    {
        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return ReadCondition(parenthesized.Expression, model, trigger);

            case PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } negation:
                return ConditionReader.Invert(ReadCondition(negation.Operand, model, trigger));

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression):
                return ReadCondition(binary.Left, model, trigger) is { } left && ReadCondition(binary.Right, model, trigger) is { } right
                    ? new LogicalCondition(left, binary.IsKind(SyntaxKind.LogicalOrExpression), right)
                    : null;

            case BinaryExpressionSyntax binary when ComparisonKinds.Of(binary.Kind()) is { } comparison:
                return ReadComparison(binary, comparison, model, trigger);

            default:
                return PropertyOf(expression, model, trigger) is { } property && property.Type.SpecialType == SpecialType.System_Boolean
                    ? new ComparisonCondition(property.Name, ComparisonKind.Equal, new LiteralSource(true))
                    : null;
        }
    }

    static ComparisonCondition? ReadComparison(BinaryExpressionSyntax binary, ComparisonKind comparison, SemanticModel model, IParameterSymbol trigger)
    {
        if (PropertyOf(binary.Left, model, trigger) is { } left)
        {
            return ConstantOf(binary.Right, model, left.Type) is { } value ? new ComparisonCondition(left.Name, comparison, value) : null;
        }

        return PropertyOf(binary.Right, model, trigger) is { } right && ConstantOf(binary.Left, model, right.Type) is { } mirrored
            ? new ComparisonCondition(right.Name, ComparisonKinds.Mirrored(comparison), mirrored)
            : null;
    }

    static LiteralSource? ConstantOf(ExpressionSyntax expression, SemanticModel model, ITypeSymbol type)
    {
        var constant = model.GetConstantValue(expression);
        if (!constant.HasValue || constant.Value is null || !IsBuiltIn(type))
        {
            return null;
        }

        return SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(expression).ConvertedType, type) ? new LiteralSource(constant.Value) : null;
    }

    static bool IsBuiltIn(ITypeSymbol type) => type.SpecialType is
        SpecialType.System_Boolean or SpecialType.System_String or
        SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16 or
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Decimal;

    static IPropertySymbol? PropertyOf(ExpressionSyntax expression, SemanticModel model, IParameterSymbol trigger)
    {
        var property = expression is IdentifierNameSyntax { } alias && model.GetSymbolInfo(alias).Symbol is ILocalSymbol local
            ? ReactionLocalAliases.Read(local, model, trigger)
            : DirectProperty(expression, model, trigger);

        return property is not null && IsBuiltIn(property.Type) && SymbolEqualityComparer.Default.Equals(property.ContainingType, trigger.Type)
            ? property : null;
    }

    static IPropertySymbol? DirectProperty(ExpressionSyntax expression, SemanticModel model, IParameterSymbol trigger) =>
        expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } member &&
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, trigger) &&
        model.GetSymbolInfo(member).Symbol is IPropertySymbol { IsStatic: false, IsIndexer: false } property
            ? property : null;
}
