// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Recognizes the early validation return and unchanged local used for a checked Stage scalar stream id.
/// </summary>
/// <param name="model">The semantic model binding the guard.</param>
/// <param name="checkedProductions">Whether the enclosing checked production shape was proven.</param>
internal sealed class StageStreamIdGuard(SemanticModel model, bool checkedProductions)
{
    const string ValidationResult = "Cratis.Arc.Validation.ValidationResult";

    /// <summary>
    /// Finds the call declaring the stream id local in a guard preceding the successful return.
    /// </summary>
    /// <param name="key">The stream id at the point of use.</param>
    /// <param name="handler">The handler returning the effect.</param>
    /// <param name="model">The model binding the declarations.</param>
    /// <param name="provenSuccess">The independently proven success return for a list append.</param>
    /// <returns>The guarded call, or null if the route may use an unchecked value.</returns>
    internal static InvocationExpressionSyntax? Find(ExpressionSyntax key, MethodDeclarationSyntax handler, SemanticModel model, ReturnStatementSyntax? provenSuccess = null)
    {
        if (ReadLocal(key, model) is not { } local || OutputCall(local) is not { } call || GuardOf(call) is not { } guard)
        {
            return null;
        }
        var returned = provenSuccess ?? key.FirstAncestorOrSelf<ReturnStatementSyntax>();
        if (guard.Parent is not BlockSyntax block || !PrecedesSuccess(key, guard, returned, model))
        {
            return null;
        }

        return !block.DescendantNodes().OfType<GotoStatementSyntax>().Any() && CommandAuthoringReader.IsUnchanged(local, handler, model) ? call : null;
    }

    /// <summary>Gets the exact negating guard for the codec call, if present.</summary>
    /// <param name="call">The codec invocation.</param>
    /// <returns>The enclosing negated branch, if proven.</returns>
    internal static IfStatementSyntax? GuardOf(InvocationExpressionSyntax call) =>
        call.Parent is PrefixUnaryExpressionSyntax { Parent: IfStatementSyntax { Else: null } guard } negation &&
        guard.Condition == negation && negation.IsKind(SyntaxKind.LogicalNotExpression) ? guard : null;

    /// <summary>Reads an argument to a bound OneOf factory with a validation failure arm.</summary>
    /// <param name="expression">The candidate factory call.</param>
    /// <param name="name">The required factory member.</param>
    /// <param name="model">The model binding the call.</param>
    /// <returns>The bound payload, if proven.</returns>
    internal static ExpressionSyntax? Payload(ExpressionSyntax expression, string name, SemanticModel model) =>
        expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax, ArgumentList.Arguments: [{ NameColon: null } payload] } call &&
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true, ContainingType.TypeArguments: [_, var failure] } method &&
        method.Name == name && method.ContainingType.Is("OneOf.OneOf`2") && failure.Is(ValidationResult) &&
        SymbolEqualityComparer.Default.Equals(method.ContainingType, model.GetTypeInfo(expression).ConvertedType) ? payload.Expression : null;

    /// <summary>
    /// Checks for the exact validation return for the codec and supplied input.
    /// </summary>
    /// <param name="call">The guarded codec call.</param>
    /// <param name="codec">The codec name.</param>
    /// <param name="property">The rendered command property name.</param>
    /// <returns>Whether the guard returns the rendered validation error.</returns>
    internal bool Rejects(InvocationExpressionSyntax call, string codec, string property)
    {
        var message = codec switch
        {
            "TryInteger" => $"Stream id property '{property}' must be between -9007199254740991 and 9007199254740991.",
            "TryText" => $"Stream id property '{property}' must be nonempty, well-formed Unicode NFC text.",
            _ => null
        };
        var payload = FailurePayload(call);
        return message is not null && IsValidationError(payload, property, expression => MatchesMessage(expression, message, call, codec));
    }

    static ILocalSymbol? ReadLocal(ExpressionSyntax key, SemanticModel model) =>
        key is IdentifierNameSyntax ? model.GetSymbolInfo(key).Symbol as ILocalSymbol : null;

    static bool PrecedesSuccess(ExpressionSyntax key, IfStatementSyntax guard, ReturnStatementSyntax? returned, SemanticModel model) =>
        returned is { Expression: { } success } && returned.Parent == guard.Parent && guard.SpanStart < key.SpanStart &&
        Payload(success, "FromT0", model) is not null;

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

    static bool IsText(ExpressionSyntax expression, string expected) =>
        expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) && literal.Token.ValueText == expected;

    ExpressionSyntax? FailurePayload(InvocationExpressionSyntax call) =>
        GuardOf(call) is { Statement: BlockSyntax { Statements: [ReturnStatementSyntax { Expression: { } failure }] } }
            ? Payload(failure, "FromT1", model) : null;

    bool IsValidationError(ExpressionSyntax? payload, string property, Func<ExpressionSyntax, bool> messageMatches) =>
        payload is InvocationExpressionSyntax
        {
            Expression: MemberAccessExpressionSyntax,
            ArgumentList.Arguments: [{ NameColon: null } text, { NameColon: null, Expression: CollectionExpressionSyntax { Elements: [ExpressionElementSyntax member] } }]
        } error &&
        model.GetSymbolInfo(error).Symbol is IMethodSymbol { IsStatic: true } method && method.Name == "Error" && method.ContainingType.Is(ValidationResult) &&
        IsText(member.Expression, property) && messageMatches(text.Expression);

    bool MatchesMessage(ExpressionSyntax expression, string message, InvocationExpressionSyntax call, string codec) =>
        IsText(expression, message) || (checkedProductions && codec == "TryText" && IsTextFailure(expression, call.ArgumentList.Arguments[0].Expression, message));

    bool IsTextFailure(ExpressionSyntax expression, ExpressionSyntax input, string message) =>
        expression is ConditionalExpressionSyntax
        {
            Condition: BinaryExpressionSyntax
            {
                Left: MemberAccessExpressionSyntax length,
                Right: LiteralExpressionSyntax { Token.Value: 0 }
            } check
        } conditional && check.IsKind(SyntaxKind.EqualsExpression) && SyntaxFactory.AreEquivalent(length.Expression, input) &&
        model.GetSymbolInfo(length).Symbol is IPropertySymbol { ContainingType.SpecialType: SpecialType.System_String } property && property.Name == "Length" &&
        IsText(conditional.WhenTrue, "A stream id text literal cannot be empty.") && IsText(conditional.WhenFalse, message);
}
