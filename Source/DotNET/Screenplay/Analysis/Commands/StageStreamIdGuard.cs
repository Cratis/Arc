// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Recognizes the early validation return and unchanged local used for a checked Stage scalar stream id.
/// </summary>
internal static class StageStreamIdGuard
{
    const string ValidationResult = "Cratis.Arc.Validation.ValidationResult";

    /// <summary>
    /// Finds the call declaring the stream id local in a guard preceding the successful return.
    /// </summary>
    /// <param name="key">The stream id at the point of use.</param>
    /// <param name="handler">The handler returning the effect.</param>
    /// <param name="model">The model binding the declarations.</param>
    /// <returns>The guarded call, or null if the route may use an unchecked value.</returns>
    internal static InvocationExpressionSyntax? Find(ExpressionSyntax key, MethodDeclarationSyntax handler, SemanticModel model)
    {
        if (key is not IdentifierNameSyntax || model.GetSymbolInfo(key).Symbol is not ILocalSymbol local ||
            OutputCall(local) is not { } call || GuardOf(call) is not { Parent: BlockSyntax block } guard)
        {
            return null;
        }
        if (key.FirstAncestorOrSelf<ReturnStatementSyntax>() is not { Parent: BlockSyntax returnBlock, Expression: { } success } returned ||
            returnBlock != block || guard.SpanStart >= returned.SpanStart || Payload(success, "FromT0", model) is null)
        {
            return null;
        }

        return !block.DescendantNodes().OfType<GotoStatementSyntax>().Any() && CommandAuthoringReader.IsUnchanged(local, handler, model) ? call : null;
    }

    /// <summary>
    /// Checks for the exact validation return for the codec and supplied input.
    /// </summary>
    /// <param name="call">The guarded codec call.</param>
    /// <param name="codec">The codec name.</param>
    /// <param name="property">The rendered command property name.</param>
    /// <param name="model">The model binding the failure expression.</param>
    /// <returns>Whether the guard returns the rendered validation error.</returns>
    internal static bool Rejects(InvocationExpressionSyntax call, string codec, string property, SemanticModel model)
    {
        var message = codec switch
        {
            "TryInteger" => $"Stream id property '{property}' must be between -9007199254740991 and 9007199254740991.",
            "TryText" => $"Stream id property '{property}' must be nonempty, well-formed Unicode NFC text.",
            _ => null
        };
        return message is not null && GuardOf(call) is { Statement: BlockSyntax { Statements: [ReturnStatementSyntax { Expression: { } failure }] } } &&
            IsValidationError(Payload(failure, "FromT1", model), property, message, model);
    }

    static InvocationExpressionSyntax? OutputCall(ILocalSymbol local)
    {
        if (local.DeclaringSyntaxReferences is not [var reference] || reference.GetSyntax() is not SingleVariableDesignationSyntax
            {
                Parent: DeclarationExpressionSyntax { Type: IdentifierNameSyntax { Identifier.Text: "var" }, Parent: ArgumentSyntax { NameColon: null } output }
            } || !output.RefKindKeyword.IsKind(SyntaxKind.OutKeyword))
        {
            return null;
        }

        return output.Parent?.Parent is InvocationExpressionSyntax { ArgumentList.Arguments: [_, var last] } call && output == last ? call : null;
    }

    static IfStatementSyntax? GuardOf(InvocationExpressionSyntax call) =>
        call.Parent is PrefixUnaryExpressionSyntax { Parent: IfStatementSyntax { Else: null } guard } negation &&
        guard.Condition == negation && negation.IsKind(SyntaxKind.LogicalNotExpression) ? guard : null;

    static bool IsValidationError(ExpressionSyntax? payload, string property, string message, SemanticModel model) =>
        payload is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax,
            ArgumentList.Arguments: [{ NameColon: null } text, { NameColon: null, Expression: CollectionExpressionSyntax { Elements: [ExpressionElementSyntax member] } }]
        } error &&
        model.GetSymbolInfo(error).Symbol is IMethodSymbol { IsStatic: true } method && method.Name == "Error" && method.ContainingType.Is(ValidationResult) &&
        IsText(text.Expression, message) && IsText(member.Expression, property);

    static ExpressionSyntax? Payload(ExpressionSyntax expression, string name, SemanticModel model) =>
        expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax, ArgumentList.Arguments: [{ NameColon: null } payload] } call &&
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true, ContainingType.TypeArguments: [_, var failure] } method &&
        method.Name == name && method.ContainingType.Is("OneOf.OneOf`2") && failure.Is(ValidationResult) &&
        SymbolEqualityComparer.Default.Equals(method.ContainingType, model.GetTypeInfo(expression).ConvertedType) ? payload.Expression : null;

    static bool IsText(ExpressionSyntax expression, string expected) =>
        expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText == expected;
}
