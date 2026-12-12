// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Reads a Stage-rendered rejecting guard whose predicate consists of Uuid comparisons.</summary>
/// <param name="model">The guard's semantic model.</param>
/// <param name="scope">The command containing the guard.</param>
/// <param name="protectedReads">The admitted protected parameters.</param>
/// <param name="diagnostics">The diagnostic sink.</param>
internal sealed class RenderedReadRequirement(SemanticModel model, ReadScope scope, IReadOnlySet<ISymbol> protectedReads, ScreenplayDiagnostics diagnostics)
{
    /// <summary>Reads a negated Stage predicate followed by a literal validation error.</summary>
    /// <param name="guard">The leading guard that rejects the command.</param>
    /// <returns>The recovered requirement, or null if the exact form was not proven.</returns>
    internal CommandRequirementModel? Read(IfStatementSyntax guard) =>
        guard.Condition is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression, Operand: var predicate } &&
        Message(guard.Statement) is { } message && Predicate(predicate) is { } condition
            ? new(condition, message) { FromRenderedReadGuard = true } : null;

    static ExpressionSyntax? SingleArgument(InvocationExpressionSyntax call) =>
        call.ArgumentList.Arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var argument }] ? argument : null;

    string? Message(StatementSyntax statement) =>
        statement is ReturnStatementSyntax { Expression: InvocationExpressionSyntax factory } &&
        SingleArgument(factory) is InvocationExpressionSyntax error && IsCall(factory, "FromT1", "OneOf.OneOf`2", "OneOf") &&
        SingleArgument(error) is LiteralExpressionSyntax { Token.Value: string message } &&
        IsCall(error, "Error", "Cratis.Arc.Validation.ValidationResult", "Cratis.Arc.Core") ? message : null;

    bool IsCall(InvocationExpressionSyntax call, string name, string type, string assembly) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true } method &&
        method.ContainingType.OriginalDefinition.Is(type) && string.Equals(method.Name, name, StringComparison.Ordinal) &&
        string.Equals(method.ContainingAssembly.Name, assembly, StringComparison.Ordinal);

    /// <summary>Reads the left-associated tree Screenplay binds back unchanged after printing without parentheses.</summary>
    ConditionModel? Predicate(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax { Expression: BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression } and } =>
            Predicate(and.Left) is { } left && Comparison(and.Right) is { } right ? new LogicalCondition(left, false, right) : null,
        _ => Comparison(expression)
    };

    ComparisonCondition? Comparison(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax { Expression: InvocationExpressionSyntax equality } => Uuid(equality, ComparisonKind.Equal),
        ParenthesizedExpressionSyntax { Expression: PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression, Operand: InvocationExpressionSyntax equality } } =>
            Uuid(equality, ComparisonKind.NotEqual),
        _ => null
    };

    ComparisonCondition? Uuid(InvocationExpressionSyntax call, ComparisonKind comparison)
    {
        if (call.ArgumentList.Arguments.Any(argument => !IsGuidOperand(argument.Expression)))
        {
            return null;
        }

        var site = new UuidConditionSite(model, scope.Location, diagnostics, CommandPath, ReadPath);
        return UuidConditions.ReadRendered(call, comparison, site, IsProperty);
    }

    bool IsGuidOperand(ExpressionSyntax operand) => model.GetTypeInfo(operand).Type is { } type && type.Is("System.Guid") &&
        SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, model.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly) && (operand is not InvocationExpressionSyntax call || SingleArgument(call) is not null);

    bool IsProperty(ExpressionSyntax expression, SemanticModel semanticModel) =>
        CommandPath(expression, semanticModel) is not null || ReadPath(expression, semanticModel) is not null;

    string? CommandPath(ExpressionSyntax expression, SemanticModel semanticModel) =>
        semanticModel.GetSymbolInfo(expression).Symbol is IPropertySymbol { DeclaredAccessibility: Accessibility.Public } property &&
        SymbolEqualityComparer.Default.Equals(property.ContainingType, scope.Command) && ConditionReader.IsSnapshotProperty(expression, semanticModel) ? property.Name : null;

    string? ReadPath(ExpressionSyntax expression, SemanticModel semanticModel) =>
        expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } &&
        semanticModel.GetSymbolInfo(receiver).Symbol is IParameterSymbol read && protectedReads.Contains(read) &&
        semanticModel.GetSymbolInfo(expression).Symbol is IPropertySymbol { DeclaredAccessibility: Accessibility.Public } property &&
        SymbolEqualityComparer.Default.Equals(property.ContainingType, read.Type) && ConditionReader.IsStoredSnapshot(property)
            ? scope.Sources.ReadPath(expression, semanticModel) : null;
}
