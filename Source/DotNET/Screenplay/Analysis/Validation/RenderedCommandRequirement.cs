// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Validation;

/// <summary>Recovers an unconditional Stage-rendered whole-command validator rule.</summary>
internal static class RenderedCommandRequirement
{
    const string ArcAssembly = "Cratis.Arc.Core";
    const string FluentAssembly = "FluentValidation";

    /// <summary>Reads the exact registration, leaving other validator rules to the ordinary reader.</summary>
    /// <param name="chain">The registration chain.</param>
    /// <param name="model">The source semantic model.</param>
    /// <param name="location">The diagnostic location.</param>
    /// <param name="diagnostics">The diagnostic collector.</param>
    /// <returns>The proven requirement, or null.</returns>
    internal static CommandRequirementModel? Read(InvocationChain chain, SemanticModel model, string location, ScreenplayDiagnostics diagnostics)
    {
        if (chain.Calls is not [var must, var withMessage] || !IsSelection(chain.Root, model))
        {
            return null;
        }
        if (Message(withMessage, model) is not { } message || Predicate(must, model) is not { } predicate ||
            !IsRegistration(withMessage, predicate.Input.Type, model))
        {
            return null;
        }

        return new RenderedRequirementPredicate(predicate.Input, model, location, diagnostics).Read(predicate.Body) is { } condition
            ? new(condition, message) { FromValidator = true } : null;
    }

    static string? Message(InvocationExpressionSyntax call, SemanticModel model) =>
        IsCall(call, "WithMessage", "FluentValidation.DefaultValidatorOptions", model) &&
        Argument(call) is LiteralExpressionSyntax { Token.Value: string message } && !message.StartsWith("$strings.", StringComparison.Ordinal) ? message : null;

    static (IParameterSymbol Input, ExpressionSyntax Body)? Predicate(InvocationExpressionSyntax call, SemanticModel model) =>
        IsCall(call, "Must", "FluentValidation.DefaultValidatorExtensions", model) &&
        Argument(call) is SimpleLambdaExpressionSyntax { Parameter: var parameter, ExpressionBody: ParenthesizedExpressionSyntax predicate } &&
        model.GetDeclaredSymbol(parameter) is IParameterSymbol input ? (input, predicate.Expression) : null;

    static bool IsSelection(InvocationExpressionSyntax root, SemanticModel model) =>
        IsCall(root, ValidationReader.RuleFor, WellKnownTypeNames.AbstractValidator, model) &&
        Argument(root) is SimpleLambdaExpressionSyntax { Parameter: var parameter, ExpressionBody: IdentifierNameSyntax subject } &&
        SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(parameter), model.GetSymbolInfo(subject).Symbol);

    static bool IsRegistration(InvocationExpressionSyntax registration, ITypeSymbol input, SemanticModel model) =>
        registration.Parent is ExpressionStatementSyntax
        {
            Parent: BlockSyntax { Parent: ConstructorDeclarationSyntax { Initializer: null, ParameterList.Parameters.Count: 0 } declaration } body
        } &&
        model.GetDeclaredSymbol(declaration) is IMethodSymbol { DeclaredAccessibility: Accessibility.Public } ctor &&
        IsCommandValidator(ctor, input) && body.Statements.All(statement => IsRule(statement, model));

    static bool IsCommandValidator(IMethodSymbol constructor, ITypeSymbol input) =>
        constructor.ContainingType is { IsAbstract: false, Arity: 0, BaseType: { TypeArguments: [var command] } parent } validator &&
        IsType(parent, "Cratis.Arc.Commands.CommandValidator`1", ArcAssembly) && SymbolEqualityComparer.Default.Equals(input, command) &&
        HasArcCommandAttribute(command) && BlocksOnError(command) &&
        validator.GetMembers().All(member => SymbolEqualityComparer.Default.Equals(member, constructor));

    static bool HasArcCommandAttribute(ITypeSymbol command) => command.GetAttribute(WellKnownTypeNames.CommandAttribute)?.AttributeClass is { } type &&
        IsType(type, WellKnownTypeNames.CommandAttribute, ArcAssembly);

    static bool BlocksOnError(ITypeSymbol command) => command.GetAttributes().Any(attribute =>
        attribute.AttributeClass is { } type && IsType(type, "Cratis.Arc.Commands.ModelBound.BlockOnValidationSeverityAttribute", ArcAssembly) &&
        attribute.ConstructorArguments is [{ Type: { } severity, Value: { } threshold }] &&
        severity.GetMembers("Error").OfType<IFieldSymbol>().Any(error => Equals(error.ConstantValue, threshold)));

    static bool IsRule(StatementSyntax statement, SemanticModel model) =>
        statement is ExpressionStatementSyntax { Expression: var expression } && InvocationChain.Unwind(expression) is { } chain &&
        (IsCall(chain.Root, ValidationReader.RuleFor, WellKnownTypeNames.AbstractValidator, model) ||
         IsCall(chain.Root, ValidationReader.RuleForEach, WellKnownTypeNames.AbstractValidator, model) ||
         (model.GetSymbolInfo(chain.Root).Symbol is IMethodSymbol { ContainingType: var type } method && string.Equals(method.Name, ValidationReader.RuleFor, StringComparison.Ordinal) &&
          IsType(type, "Cratis.Arc.Validation.BaseValidator`1", ArcAssembly)));

    static bool IsCall(InvocationExpressionSyntax call, string name, string type, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol method && string.Equals(method.Name, name, StringComparison.Ordinal) &&
        IsType((method.ReducedFrom ?? method).ContainingType, type, FluentAssembly);

    static bool IsType(INamedTypeSymbol type, string name, string assembly) => type.Is(name) && type.ContainingAssembly.Name == assembly;

    static ExpressionSyntax? Argument(InvocationExpressionSyntax call) =>
        call.ArgumentList.Arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0, Expression: var expression }] ? expression : null;
}
