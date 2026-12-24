// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Recognizes the explicit lifecycle calls that run a step exactly once, where the scenario reader states it.</summary>
/// <remarks>Anything not recognized here has to be followed as a call of its own, because its order or count is unknown.</remarks>
internal static class LifecycleCalls
{
    const string InitializeMethod = "InitializeAsync";

    /// <summary>Checks whether a call leaves its target running as the target is read on its own.</summary>
    /// <param name="body">The body the call is written in.</param>
    /// <param name="step">The step the body is, or null for a helper.</param>
    /// <param name="call">The call to check.</param>
    /// <param name="model">The model owning the call.</param>
    /// <returns>True when the target needs no reading through this call.</returns>
    public static bool RunsAsWritten(SyntaxNode body, string? step, InvocationExpressionSyntax call, SemanticModel model)
    {
        if (body.FirstAncestorOrSelf<MethodDeclarationSyntax>() is not { ParameterList.Parameters.Count: 0 } declaration)
        {
            return false;
        }

        if (step == InitializeMethod)
        {
            return IsOrderedRun(body, call, model);
        }

        return (step == SpecificationMembers.EstablishMethod || step == SpecificationMembers.BecauseMethod) &&
            declaration.Modifiers.Any(SyntaxKind.OverrideKeyword) && IsLeadingBaseCall(body, step, call, model);
    }

    /// <summary>Checks whether a body calls the base of a step.</summary>
    /// <param name="body">The body to check.</param>
    /// <param name="step">The name of the step.</param>
    /// <param name="model">The model owning the body.</param>
    /// <returns>True when the body calls it.</returns>
    public static bool CallsBase(SyntaxNode body, string step, SemanticModel model) =>
        InvocationsIn(body).Any(invocation => RunOf(invocation, model) == $"base.{step}");

    /// <summary>Finds a step a body calls on the scenario more than once.</summary>
    /// <param name="body">The body to check.</param>
    /// <param name="model">The model owning the body.</param>
    /// <returns>The name of the repeated step, or null when none is repeated.</returns>
    public static string? RepeatedStep(SyntaxNode body, SemanticModel model) => InvocationsIn(body)
        .Select(invocation => RunOf(invocation, model))
        .Where(name => name == SpecificationMembers.EstablishMethod || name == SpecificationMembers.BecauseMethod)
        .GroupBy(name => name)
        .FirstOrDefault(runs => runs.Count() > 1)?.Key;

    static bool IsOrderedRun(SyntaxNode body, InvocationExpressionSyntax call, SemanticModel model)
    {
        var runs = InvocationsIn(body)
            .Select(invocation => (Invocation: invocation, Name: RunOf(invocation, model)))
            .Where(_ => _.Name is not null)
            .ToArray();

        return IsOrdered(string.Join(',', runs.Select(_ => _.Name))) &&
            runs.Any(_ => _.Invocation == call) &&
            runs.All(_ => RunsOnce(_.Invocation, body, model));
    }

    static bool IsOrdered(string runs) =>
        runs == SpecificationMembers.EstablishMethod || runs == SpecificationMembers.BecauseMethod || runs == InitializeMethod ||
        runs == $"{SpecificationMembers.EstablishMethod},{SpecificationMembers.BecauseMethod}";

    static string? RunOf(InvocationExpressionSyntax invocation, SemanticModel model)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: var name } || !IsLifecycle(name))
        {
            return null;
        }

        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax } => name == InitializeMethod ? name : $"base.{name}",
            IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } =>
                name == InitializeMethod ? $"this.{name}" : name,
            _ => null
        };
    }

    static bool IsLifecycle(string name) =>
        name == SpecificationMembers.EstablishMethod || name == SpecificationMembers.BecauseMethod || name == InitializeMethod;

    static bool IsLeadingBaseCall(SyntaxNode body, string step, InvocationExpressionSyntax call, SemanticModel model)
    {
        var baseCalls = InvocationsIn(body).Where(invocation => RunOf(invocation, model) == $"base.{step}").ToArray();

        return baseCalls.Length == 1 && baseCalls[0] == call && RunsOnce(call, body, model) &&
            !InvocationsIn(body).Any(invocation => invocation.SpanStart < call.SpanStart && ChangesState(invocation, model));
    }

    static bool ChangesState(InvocationExpressionSyntax invocation, SemanticModel model) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method &&
        ScenarioStartingStateCalls.Classify(method) != ScenarioStartingStateCalls.Kind.Ignored &&
        !ScenarioStartingStateCalls.IsSubstituteSetup(invocation, method, model);

    static IEnumerable<InvocationExpressionSyntax> InvocationsIn(SyntaxNode body) =>
        body.DescendantNodesAndSelf(descendIntoChildren: _ => _ is not LocalFunctionStatementSyntax).OfType<InvocationExpressionSyntax>();

    static bool RunsOnce(InvocationExpressionSyntax call, SyntaxNode body, SemanticModel model) =>
        StepsTaken.AlwaysCompletesThrough(call, body) && model.GetSymbolInfo(call).Symbol is IMethodSymbol method && Completes(call, method);

    static bool Completes(InvocationExpressionSyntax call, IMethodSymbol method)
    {
        if (method.ReturnsVoid)
        {
            return !method.IsAsync;
        }

        SyntaxNode awaited = call.Parent is MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax configured } access &&
            access.Name.Identifier.ValueText == nameof(Task.ConfigureAwait)
            ? configured
            : call;

        return awaited.Parent is AwaitExpressionSyntax or ReturnStatementSyntax or ArrowExpressionClauseSyntax;
    }
}
