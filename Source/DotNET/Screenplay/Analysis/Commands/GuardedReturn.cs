// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Recognizes a Stage-rendered success return following rejection guards already stated by the model.</summary>
internal static class GuardedReturn
{
    const string ValidationResult = "Cratis.Arc.Validation.ValidationResult";

    /// <summary>Reads the success expression only when every preceding statement is a represented rejection.</summary>
    /// <param name="handler">The handler declaring the result type.</param>
    /// <param name="body">The handler body.</param>
    /// <param name="model">The semantic model of the handler.</param>
    /// <param name="consumedGuards">The guards already represented in the model.</param>
    /// <returns>The proven success expression, or null.</returns>
    internal static ExpressionSyntax? Read(IMethodSymbol handler, SyntaxNode body, SemanticModel model, IReadOnlySet<SyntaxNode> consumedGuards) =>
        body is BlockSyntax { Statements.Count: > 1 } block &&
        block.Statements.Take(block.Statements.Count - 1).All(statement =>
            statement is IfStatementSyntax { Else: null } guard && consumedGuards.Contains(guard) && IsRejection(guard, handler, model))
            ? Success(handler, block, model) : null;

    /// <summary>Determines whether the last statement returns the exact empty event collection.</summary>
    /// <param name="handler">The handler declaring the result type.</param>
    /// <param name="body">The handler body.</param>
    /// <param name="model">The semantic model of the handler.</param>
    /// <returns>Whether the success value is the empty collection of event wrappers.</returns>
    internal static bool ReturnsNoEvents(IMethodSymbol handler, SyntaxNode body, SemanticModel model) =>
        Success(handler, body, model) is CollectionExpressionSyntax { Elements.Count: 0 } &&
        handler.ReturnType is INamedTypeSymbol { TypeArguments: [INamedTypeSymbol enumerable, _] } &&
        enumerable.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T &&
        enumerable.TypeArguments is [var item] && item.Is(EventWrapperType.MetadataName);

    /// <summary>Determines whether the rejection has no arguments other than its constant message.</summary>
    /// <param name="guard">The leading guard to inspect.</param>
    /// <param name="handler">The handler declaring the result type.</param>
    /// <param name="model">The semantic model of the handler.</param>
    /// <returns>Whether the guard returns the exact validation-error result.</returns>
    internal static bool IsRejection(IfStatementSyntax guard, IMethodSymbol handler, SemanticModel model)
    {
        var returned = guard.Statement is BlockSyntax { Statements: [ReturnStatementSyntax error] } ? error : guard.Statement as ReturnStatementSyntax;

        return IsSupportedCondition(guard.Condition, model) && returned?.Expression is InvocationExpressionSyntax factory &&
            FactoryArgument(handler, factory, model, "FromT1") is InvocationExpressionSyntax call && IsConstantError(call, model);
    }

    static bool IsSupportedCondition(ExpressionSyntax condition, SemanticModel model)
    {
        // Stage uses a null pattern for absence. An overloaded equality could make a null comparison reject for other reasons.
        var isNullPattern = MappingSourceReader.Unwrap(condition) is IsPatternExpressionSyntax;

        return isNullPattern || ProtectedReadGuards.AbsenceOf(condition, model) is null;
    }

    static ExpressionSyntax? Success(IMethodSymbol handler, SyntaxNode body, SemanticModel model) =>
        body is BlockSyntax { Statements: [.., ReturnStatementSyntax { Expression: InvocationExpressionSyntax factory }] }
            ? FactoryArgument(handler, factory, model, "FromT0") : null;

    static ExpressionSyntax? FactoryArgument(IMethodSymbol handler, InvocationExpressionSyntax call, SemanticModel model, string name) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true } method && method.Name == name &&
        IsValidationUnion(method.ContainingType) && SymbolEqualityComparer.Default.Equals(method.ContainingType, handler.ReturnType) ? Argument(call) : null;

    static bool IsValidationUnion(INamedTypeSymbol union) => union.Is("OneOf.OneOf`2") && union.ContainingAssembly.Name == "OneOf" &&
        union.TypeArguments is [_, var error] && IsValidationResult(error);

    static bool IsConstantError(InvocationExpressionSyntax call, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true } method && string.Equals(method.Name, "Error", StringComparison.Ordinal) && IsValidationResult(method.ContainingType) &&
        Argument(call) is { } message && model.GetConstantValue(message) is { HasValue: true, Value: string };

    static bool IsValidationResult(ITypeSymbol type) => type.Is(ValidationResult) && type.ContainingAssembly.Name == "Cratis.Arc.Core";

    static ExpressionSyntax? Argument(InvocationExpressionSyntax call) =>
        call.ArgumentList.Arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var argument }] ? argument : null;
}
