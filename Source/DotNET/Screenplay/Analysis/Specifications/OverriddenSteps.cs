// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Resolves what overriding a lifecycle step means for the steps that run.</summary>
/// <param name="models">The models owning the authored steps.</param>
internal sealed class OverriddenSteps(SemanticModels models)
{
    /// <summary>Finds the override that runs when a step is called on the scenario itself.</summary>
    /// <param name="chain">The scenario's types, base first.</param>
    /// <param name="step">The step as bound at the call.</param>
    /// <returns>The most derived override, or the step itself when nothing overrides it.</returns>
    public IMethodSymbol MostDerived(IReadOnlyList<INamedTypeSymbol> chain, IMethodSymbol step)
    {
        var target = Authored(step);
        return chain.Reverse()
            .SelectMany(type => type.GetMembers(step.Name).OfType<IMethodSymbol>())
            .FirstOrDefault(method => Overrides(method, target)) ?? step;
    }

    /// <summary>Finds a base step that never runs because its override does not call it.</summary>
    /// <param name="chain">The scenario's types, base first.</param>
    /// <returns>Why the scenario cannot be read, or null when every base step with work to do runs.</returns>
    public string? NeverRun(IReadOnlyList<INamedTypeSymbol> chain) => chain
        .SelectMany(type => type.GetMembers().OfType<IMethodSymbol>())
        .Where(IsOverriddenStep)
        .Select(NeverRunBy)
        .FirstOrDefault(_ => _ is not null);

    static bool IsOverriddenStep(IMethodSymbol method) => method.IsOverride &&
        (method.Name == SpecificationMembers.EstablishMethod || method.Name == SpecificationMembers.BecauseMethod);

    static bool DoesSomething(SyntaxNode body) => body.DescendantNodesAndSelf()
        .Any(node => node is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or AssignmentExpressionSyntax);

    string? NeverRunBy(IMethodSymbol method)
    {
        var overridden = Authored(method.OverriddenMethod!);
        if (!HandlerBodies.Of(overridden).Any(DoesSomething) || CallsBase(method))
        {
            return null;
        }

        return $"'{method.Name}' in '{method.ContainingType.ToDisplayString()}' overrides the one in '{overridden.ContainingType.ToDisplayString()}' " +
            $"without calling 'base.{method.Name}', so what the base step sets up never happens";
    }

    bool CallsBase(IMethodSymbol method) => HandlerBodies.Of(method)
        .Any(body => models.For(body.SyntaxTree) is { } model && LifecycleCalls.CallsBase(body, method.Name, model));

    bool Overrides(IMethodSymbol method, IMethodSymbol target)
    {
        for (var current = method.OverriddenMethod; current is not null; current = current.OverriddenMethod)
        {
            if (SymbolEqualityComparer.Default.Equals(Authored(current), target))
            {
                return true;
            }
        }

        return false;
    }

    IMethodSymbol Authored(IMethodSymbol method) => models.SourceOf(method.OriginalDefinition) ?? method.OriginalDefinition;
}
