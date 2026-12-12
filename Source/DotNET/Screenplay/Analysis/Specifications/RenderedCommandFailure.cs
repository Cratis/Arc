// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable MA0136 // The rendered text is compared token by token.

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Proves the complete Stage-rendered caller and failure facts together with their action.</summary>
/// <param name="caller">The proved scoped caller.</param>
/// <param name="denied">Whether the facts assert authorization denial.</param>
/// <param name="message">The exact first validation message.</param>
/// <param name="integral">The proved typed integral fixture.</param>
internal sealed class RenderedCommandFailure(
    SpecificationCallerRecovery caller,
    bool denied,
    LiteralExpressionSyntax? message,
    RenderedCommandFailure.IntegralFixture? integral)
{
    const string PrincipalAccessor = "Cratis.Arc.Authorization.CurrentPrincipalAccessor";
    const string RequestAccessor = "Cratis.Arc.Http.HttpRequestContextAccessor";
    const string ChronicleExtensions = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioChronicleExtensions";
    const string Equality = "Cratis.Specifications.ShouldEqualityExtensions";
    const string ResultAssertions = "Cratis.Arc.Testing.Commands.CommandResultShouldExtensions";

    /// <summary>Gets the caller scoped around the command execution.</summary>
    internal SpecificationCallerRecovery Caller { get; } = caller;

    /// <summary>Gets whether the scenario asserts a denial rather than a validation failure.</summary>
    internal bool Denied { get; } = denied;

    /// <summary>Admits only the exact scoped or integral failure shape emitted by Stage.</summary>
    /// <param name="declaration">The complete scenario class.</param>
    /// <param name="command">The command resolved by the scenario field.</param>
    /// <param name="model">The model binding the source.</param>
    /// <returns>The failure evidence, or null for an unsupported shape.</returns>
    internal static RenderedCommandFailure? Describe(TypeDeclarationSyntax declaration, INamedTypeSymbol command, SemanticModel model)
    {
        if (MethodNamed(declaration, "Because") is not { } because || ActionOf(because, command, model) is not { } action)
        {
            return null;
        }

        return because.Body is null
            ? DescribeIntegral(declaration, action, model)
            : DescribeScoped(declaration, command, because, action, model);
    }

    /// <summary>Records the outcome after the command action has been recovered.</summary>
    /// <param name="draft">The draft for the proved scenario.</param>
    internal void ReadOutcome(SpecificationDraft draft)
    {
        if (Denied)
        {
            draft.Denied = true;
        }
        else if (message is not null)
        {
            draft.AddError(message.Token.ValueText, message.GetLocation());
        }
    }

    /// <summary>Gets the already proved integral fixture value at its single use.</summary>
    /// <param name="expression">The use being read.</param>
    /// <returns>The literal only at that use.</returns>
    internal LiteralSource? IntegralValue(ExpressionSyntax expression) =>
        integral is { } fixture && fixture.Use.SyntaxTree == expression.SyntaxTree && fixture.Use.Span == expression.Span
            ? new RenderedNumericLiteral(fixture.Value)
            : null;

    static RenderedCommandFailure? DescribeIntegral(TypeDeclarationSyntax declaration, ObjectCreationExpressionSyntax action, SemanticModel model) =>
        FirstError(declaration) is { } error && ReadIntegral(action, model) is { } integral && ProvesFailure(declaration, action, null, false, error, model)
            ? new(new(null, null), false, error, integral)
            : null;

    static RenderedCommandFailure? DescribeScoped(
        TypeDeclarationSyntax declaration,
        INamedTypeSymbol command,
        MethodDeclarationSyntax because,
        ObjectCreationExpressionSyntax action,
        SemanticModel model)
    {
        if (!command.HasAttribute(WellKnownTypeNames.AuthorizeAttribute) || ScopedPrincipal(because, model) is not { } principal)
        {
            return null;
        }

        var denied = MethodNamed(declaration, "should_be_denied") is not null;
        var error = denied ? null : FirstError(declaration);
        if ((!denied && error is null) || !ProvesFailure(declaration, action, principal, denied, error, model))
        {
            return null;
        }

        var caller = SpecificationPrincipalReader.Read(principal, model);
        return caller.Reason is null ? new(caller, denied, error, null) : null;
    }

    static bool ProvesFailure(
        TypeDeclarationSyntax declaration,
        ObjectCreationExpressionSyntax action,
        ExpressionSyntax? principal,
        bool denied,
        LiteralExpressionSyntax? message,
        SemanticModel model) =>
        Matches(declaration, action, principal, denied, message) &&
        IsAppendedEventsAssertion(declaration, model) &&
        declaration.DescendantNodes().OfType<InvocationExpressionSyntax>().All(call =>
            model.GetSymbolInfo(call).Symbol is IMethodSymbol method && IsStageCall(method, declaration, model));

    static MethodDeclarationSyntax? MethodNamed(TypeDeclarationSyntax declaration, string name) =>
        declaration.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(method => method.Identifier.ValueText == name);

    static ObjectCreationExpressionSyntax? ActionOf(MethodDeclarationSyntax because, INamedTypeSymbol command, SemanticModel model)
    {
        var executions = because.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(call => model.GetSymbolInfo(call).Symbol is IMethodSymbol execute && string.Equals(execute.Name, "Execute", StringComparison.Ordinal) && execute.ContainingType.Is(WellKnownTypeNames.CommandScenario))
            .ToList();
        return executions is [{ ArgumentList.Arguments: [{ Expression: ObjectCreationExpressionSyntax { Initializer: null } action }] }] &&
            SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(action).Type, command) ? action : null;
    }

    static bool IsAppendedEventsAssertion(TypeDeclarationSyntax declaration, SemanticModel model) =>
        declaration.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(member =>
            member.Name.Identifier.ValueText == "AppendedEvents" &&
            model.GetSymbolInfo(member).Symbol is IPropertySymbol property &&
            (property.ContainingType.Is(ChronicleExtensions) || property.ContainingType.ContainingType.Is(ChronicleExtensions)));

    static ExpressionSyntax? ScopedPrincipal(MethodDeclarationSyntax because, SemanticModel model)
    {
        if (because.Body?.Statements is not
            [LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: ExpressionSyntax principal }] },
             LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: ObjectCreationExpressionSyntax accessor }] },
             LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: InvocationExpressionSyntax call }] }, _] ||
            !IsRequestAccessor(accessor, model) || !IsScopeCall(call, model))
        {
            return null;
        }

        return principal;
    }

    static bool IsRequestAccessor(ObjectCreationExpressionSyntax accessor, SemanticModel model) =>
        model.GetTypeInfo(accessor).Type.Is(PrincipalAccessor) &&
        accessor.ArgumentList?.Arguments is [{ Expression: ObjectCreationExpressionSyntax request }] && model.GetTypeInfo(request).Type.Is(RequestAccessor);

    static bool IsScopeCall(InvocationExpressionSyntax call, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol method && string.Equals(method.Name, "BeginScope", StringComparison.Ordinal) && method.ContainingType.Is(PrincipalAccessor);

    static LiteralExpressionSyntax? FirstError(TypeDeclarationSyntax declaration) =>
        MethodNamed(declaration, "should_report_the_expected_first_error")
            is { ExpressionBody.Expression: InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax literal }] } } && literal.IsKind(SyntaxKind.StringLiteralExpression)
                ? literal : null;

    static bool IsStageCall(IMethodSymbol method, TypeDeclarationSyntax declaration, SemanticModel model)
    {
        var owner = (method.ReducedFrom ?? method).ContainingType;
        return owner.Is(Equality) || owner.Is(ResultAssertions) || owner.Is("System.Linq.Enumerable") || owner.Is(PrincipalAccessor) ||
            owner.Is(WellKnownTypeNames.CommandScenario) || IsPolicyRegistration(method, declaration, model);
    }

    static bool IsPolicyRegistration(IMethodSymbol method, TypeDeclarationSyntax declaration, SemanticModel model) =>
        string.Equals(method.Name, "Register", StringComparison.Ordinal) &&
        string.Equals(method.ContainingType.Name, "Registration", StringComparison.Ordinal) &&
        string.Equals(method.ContainingNamespace.Name, "GeneratedPolicies", StringComparison.Ordinal) &&
        method.Parameters is [{ Type: var services }] && services.Is("Microsoft.Extensions.DependencyInjection.IServiceCollection") &&
        model.GetDeclaredSymbol(declaration) is INamedTypeSymbol scenario && IsWithin(scenario.ContainingNamespace, method.ContainingNamespace.ContainingNamespace);

    static bool IsWithin(INamespaceSymbol? space, INamespaceSymbol root) =>
        space?.IsGlobalNamespace == false && (SymbolEqualityComparer.Default.Equals(space, root) || IsWithin(space.ContainingNamespace, root));

    static IntegralFixture? ReadIntegral(ObjectCreationExpressionSyntax action, SemanticModel model) =>
        action.ArgumentList?.Arguments.Select(argument => argument.Expression).OfType<ObjectCreationExpressionSyntax>().ToList() is [var initializer] &&
        IntegralConceptValue(initializer, model) is { } value && EncodesExactly(value) ? new(initializer, value) : null;

    /// <summary>Checks the numeric model's double encoding without casting a value rounded beyond Int64.MaxValue back to long.</summary>
    /// <param name="value">The exact Int64 fixture value.</param>
    /// <returns>Whether the value survives unchanged.</returns>
    static bool EncodesExactly(decimal value) => (double)value < 9223372036854775808d && (long)(double)value == (long)value;

    static decimal? IntegralConceptValue(ObjectCreationExpressionSyntax initializer, SemanticModel model)
    {
        if (model.GetTypeInfo(initializer).Type is not INamedTypeSymbol type ||
            type.FindBase(WellKnownTypeNames.ConceptAs) is not { TypeArguments: [var backing] } || backing.SpecialType != SpecialType.System_Int64 ||
            MappingSourceReader.ConceptValueOf(initializer, model, type, type, backing, backing) is not { } literal)
        {
            return null;
        }

        return RenderedNumericValues.DirectNumber(literal, backing, model);
    }

    static bool Matches(
        TypeDeclarationSyntax declaration,
        ObjectCreationExpressionSyntax action,
        ExpressionSyntax? principal,
        bool denied,
        LiteralExpressionSyntax? message)
    {
        const string Count = "_scenario.AppendedEvents.Count(entry => entry.Result.IsSuccess)";
        var establish = principal is null ? string.Empty : $$"""
            void Establish()
            {
                Registration.Register(_scenario.Services);
                _givenEventCount = {{Count}};
            }
            """;
        var execution = $"_result = await _scenario.Execute({action});";
        var actionBody = principal is null ? $"=> {execution}" : $$"""
            {
                var principal = {{principal}};
                var principalOverride = new CurrentPrincipalAccessor(new HttpRequestContextAccessor());
                using var scope = principalOverride.BeginScope(principal);
                {{execution}}
            }
            """;
        var facts = denied
            ? "[Fact] void should_be_denied() => _result.IsAuthorized.ShouldBeFalse();"
            : $$"""
                [Fact] void should_not_succeed() => _result.ShouldNotBeSuccessful();
                [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
                [Fact] void should_report_the_expected_first_error() => _result.ValidationResults.First().Message.ShouldEqual({{message}});
                """;
        var template = $$"""
            public class {{declaration.Identifier}} : Specification, IDisposable
            {
                readonly CommandScenario<{{action.Type}}> _scenario = new();
                CommandResult _result = null!;
                int _givenEventCount = 0;
                {{establish}}
                async Task Because() {{actionBody}}
                {{facts}}
                [Fact] void should_not_append_events() => {{Count}}.ShouldEqual(_givenEventCount);
                public void Dispose() => _scenario.Dispose();
            }
            """;
        return SyntaxFactory.AreEquivalent(declaration, SyntaxFactory.ParseMemberDeclaration(template));
    }

    /// <summary>The occurrence and exact numeric value of the generated fixture.</summary>
    /// <param name="Use">The argument occurrence.</param>
    /// <param name="Value">The exact number.</param>
    internal sealed record IntegralFixture(ObjectCreationExpressionSyntax Use, decimal Value);
}
