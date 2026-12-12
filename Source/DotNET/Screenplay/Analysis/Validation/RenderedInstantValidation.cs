// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Validation;

/// <summary>
/// Reads Stage's unconditional, single-property instant validation registration.
/// </summary>
internal static class RenderedInstantValidation
{
    const string Instant = "System.DateTimeOffset";
    const string FluentExtensions = "FluentValidation.DefaultValidatorExtensions";
    const string FluentOptions = "FluentValidation.DefaultValidatorOptions";

    static readonly Dictionary<ComparisonKind, (ValidationRuleKind Kind, string DefaultWording)> _rules = new()
    {
        [ComparisonKind.Equal] = (ValidationRuleKind.Equal, "equal"),
        [ComparisonKind.NotEqual] = (ValidationRuleKind.NotEqual, "not equal"),
        [ComparisonKind.GreaterThan] = (ValidationRuleKind.GreaterThan, "be greater than"),
        [ComparisonKind.GreaterThanOrEqual] = (ValidationRuleKind.GreaterThanOrEqual, "be at least"),
        [ComparisonKind.LessThan] = (ValidationRuleKind.LessThan, "be less than"),
        [ComparisonKind.LessThanOrEqual] = (ValidationRuleKind.LessThanOrEqual, "be at most")
    };

    /// <summary>Recovers the rule only when every part of the Stage chain is proven.</summary>
    /// <param name="chain">The validator registration.</param>
    /// <param name="scope">Any enclosing validation condition.</param>
    /// <param name="model">The source semantic model.</param>
    /// <returns>The validation rule, or null to keep the existing code-only behavior.</returns>
    internal static ValidationRuleModel? Read(InvocationChain chain, string? scope, SemanticModel model)
    {
        if (scope is not null || chain.Calls is not [var must, var withMessage] || !IsCommandRegistration(withMessage, model))
        {
            return null;
        }

        var property = ReadProperty(chain.Root, model);
        var message = ReadMessage(withMessage, model);
        return property is not null && message is not null ? ReadRule(must, property, message, model) : null;
    }

    static ValidationRuleModel? ReadRule(InvocationExpressionSyntax must, string property, string message, SemanticModel model)
    {
        if (ReadPredicate(must, model) is not { } predicate || !_rules.TryGetValue(predicate.Comparison, out var rule))
        {
            return null;
        }

        var defaultMessage = $"A value must {rule.DefaultWording} '{predicate.Literal}'.";
        return new(property, rule.Kind, predicate.Literal, string.Equals(message, defaultMessage, StringComparison.Ordinal) ? null : message);
    }

    static string? ReadMessage(InvocationExpressionSyntax call, SemanticModel model) =>
        IsFluentCall(call, ValidationChainReader.WithMessage, FluentOptions, model) && OneArgument(call) is LiteralExpressionSyntax { Token.Value: string message }
            ? message : null;

    static string? ReadProperty(InvocationExpressionSyntax root, SemanticModel model)
    {
        if (OneArgument(root) is not SimpleLambdaExpressionSyntax { Parameter: var parameter, ExpressionBody: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } access } ||
            !SameParameter(receiver, parameter, model))
        {
            return null;
        }

        return model.GetSymbolInfo(access).Symbol is IPropertySymbol property && IsRequiredStoredProperty(property) && IsRequiredInstantSelection(root, property.Type, model)
            ? property.Name : null;
    }

    static bool IsRequiredStoredProperty(IPropertySymbol property) =>
        !DateComparisonOperands.IsOptional(property.Type) && ConditionReader.IsStoredSnapshot(property);

    static bool IsRequiredInstantSelection(InvocationExpressionSyntax root, ITypeSymbol type, SemanticModel model)
    {
        if (model.GetSymbolInfo(root).Symbol is not IMethodSymbol { Name: "RuleFor", TypeArguments: [var selected] } method)
        {
            return false;
        }

        return type.Is(Instant)
            ? IsDeclaredBy(method, WellKnownTypeNames.AbstractValidator, "FluentValidation") && SymbolEqualityComparer.Default.Equals(type, selected)
            : IsDeclaredBy(method, "Cratis.Arc.Validation.BaseValidator`1", "Cratis.Arc.Core") &&
                type.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [var backing] } concept &&
                concept.ContainingAssembly.Name == "Cratis.Fundamentals" && backing.Is(Instant) && SymbolEqualityComparer.Default.Equals(backing, selected);
    }

    static bool IsCommandRegistration(InvocationExpressionSyntax registration, SemanticModel model) =>
        registration.Parent is ExpressionStatementSyntax { Parent: BlockSyntax { Parent: ConstructorDeclarationSyntax { Initializer: null } constructor } } &&
        model.GetDeclaredSymbol(constructor) is IMethodSymbol { ContainingType.BaseType: { TypeArguments: [var command] } parent } &&
        parent.Is("Cratis.Arc.Commands.CommandValidator`1") && parent.ContainingAssembly.Name == "Cratis.Arc.Core" && CommandReader.IsCommand(command);

    static (ComparisonKind Comparison, string Literal)? ReadPredicate(InvocationExpressionSyntax must, SemanticModel model)
    {
        if (!IsFluentCall(must, "Must", FluentExtensions, model) ||
            OneArgument(must) is not SimpleLambdaExpressionSyntax { Parameter: var parameter, ExpressionBody: BinaryExpressionSyntax comparison })
        {
            return null;
        }

        if (DateConditions.ReadCompareTo(comparison, model) is not { Left: IdentifierNameSyntax receiver, Right: ObjectCreationExpressionSyntax literal } operands ||
            !SameParameter(receiver, parameter, model))
        {
            return null;
        }

        return ReadInstant(literal, model) is { } canonical ? (operands.Comparison, canonical) : null;
    }

    static string? ReadInstant(ObjectCreationExpressionSyntax creation, SemanticModel model)
    {
        if (creation is not
            {
                Initializer: null,
                ArgumentList.Arguments: [{ NameColon: null, Expression: LiteralExpressionSyntax { Token.Value: long ticks } }, { NameColon: null, Expression: MemberAccessExpressionSyntax offset }],
            } || !IsUtcTickConstructor(creation, offset, model))
        {
            return null;
        }

        return ticks >= 0 && ticks <= DateTime.MaxValue.Ticks
            ? new DateTimeOffset(ticks, TimeSpan.Zero).UtcDateTime.ToString("O", CultureInfo.InvariantCulture) : null;
    }

    static bool IsUtcTickConstructor(ObjectCreationExpressionSyntax creation, MemberAccessExpressionSyntax offset, SemanticModel model) =>
        model.GetSymbolInfo(creation).Symbol is IMethodSymbol { ContainingType: var type, MethodKind: MethodKind.Constructor, Parameters: [{ Type.SpecialType: SpecialType.System_Int64 }, { Type: var offsetType }] } &&
        type.Is(Instant) && offsetType.Is("System.TimeSpan") && IsFrameworkZero(offset, offsetType, model);

    static bool IsFrameworkZero(MemberAccessExpressionSyntax offset, ITypeSymbol offsetType, SemanticModel model) =>
        model.GetSymbolInfo(offset).Symbol is IFieldSymbol { IsStatic: true, IsReadOnly: true } zero &&
        string.Equals(zero.Name, nameof(TimeSpan.Zero), StringComparison.Ordinal) && SymbolEqualityComparer.Default.Equals(zero.ContainingType, offsetType);

    static bool SameParameter(IdentifierNameSyntax receiver, ParameterSyntax parameter, SemanticModel model) =>
        model.GetSymbolInfo(receiver).Symbol is IParameterSymbol read && SymbolEqualityComparer.Default.Equals(read, model.GetDeclaredSymbol(parameter));

    static ExpressionSyntax? OneArgument(InvocationExpressionSyntax call) =>
        call.ArgumentList.Arguments is [{ NameColon: null, Expression: var expression }] ? expression : null;

    static bool IsFluentCall(InvocationExpressionSyntax call, string name, string owner, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { ReducedFrom: { } extension } && extension.Name == name && IsDeclaredBy(extension, owner, "FluentValidation");

    static bool IsDeclaredBy(IMethodSymbol method, string typeName, string assemblyName) =>
        method.ContainingType.Is(typeName) && string.Equals(method.ContainingAssembly.Name, assemblyName, StringComparison.Ordinal);
}
