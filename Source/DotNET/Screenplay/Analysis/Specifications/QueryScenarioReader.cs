// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Queries;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Recovers the rejection and empty-result outcomes of a Stage-rendered hosted query scenario.
/// </summary>
/// <param name="models">The semantic models resolving the scenario sources.</param>
/// <param name="catalog">The queries the application declares.</param>
internal sealed class QueryScenarioReader(SemanticModels models, IReadOnlyList<SpecificationQueryCatalog.Entry> catalog)
{
    readonly ScreenplayNaming _naming = new();
    readonly MappingSourceReader _sources = new(new ScreenplayDiagnostics());

    /// <summary>Determines whether the fixture's action calls the hosted query API.</summary>
    /// <param name="type">The fixture declaring the action.</param>
    /// <returns>Whether a declared <c>Because</c> calls <c>QueryScenario.Perform</c>.</returns>
    internal bool HasPerformAction(INamedTypeSymbol type) =>
        type.GetMembers(SpecificationMembers.BecauseMethod).OfType<IMethodSymbol>()
            .SelectMany(method => method.DeclaringSyntaxReferences)
            .Any(reference => reference.GetSyntax() is MethodDeclarationSyntax because &&
                models.For(because.SyntaxTree) is { } model && RenderedQueryScenario.HasPerformCall(because, model));

    /// <summary>Recovers a hosted query call and its exact expected outcome.</summary>
    /// <param name="type">The rendered scenario type.</param>
    /// <param name="slice">The namespace of the slice the scenario is placed in.</param>
    /// <param name="reason">Why recovery was refused, if applicable.</param>
    /// <returns>The scenario's query expectation if recoverable, or null.</returns>
    internal SpecificationQueryModel? Read(INamedTypeSymbol type, string slice, out string? reason)
    {
        reason = "its QueryScenario does not perform one exact application query in this slice";
        if (ReadCall(type) is not { } action || Match(action.Call, action.Model, slice) is not { } query)
        {
            return null;
        }

        reason = "its QueryScenario setup or arguments cannot be stated exactly";
        var assertions = SpecificationMembers.AssertionsIn(type).ToArray();
        if (!RenderedQueryScenario.IsExactShell(action.Source, query.Method.ContainingType, action.Model, assertions.Length) ||
            Arguments(action, query) is not { } arguments)
        {
            return null;
        }

        if (MarkedArgument(action, query) is { } refusal)
        {
            reason = refusal;
            return null;
        }

        reason = "its QueryScenario assertions do not state an exact validation error or empty result";
        if (Outcome(query.Method, assertions, action.Model) is not { } outcome || !CanState(outcome))
        {
            return null;
        }

        reason = null;
        return new(query.Application.Method.Name, arguments, []) { Outcome = outcome };
    }

    static SpecificationQueryOutcome? Outcome(IMethodSymbol method, IMethodSymbol[] assertions, SemanticModel model)
    {
        var returns = UnwrapTask(method.ReturnType);
        var element = RowType(returns);
        if (!SymbolEqualityComparer.Default.Equals(element ?? returns, method.ContainingType))
        {
            return null;
        }

        var outcome = RenderedQueryAssertions.Read(assertions, model, element is not null);
        return outcome is SpecificationQueryOutcome.NoResult && element is null && returns.NullableAnnotation != NullableAnnotation.Annotated
            ? null
            : outcome;
    }

    static ITypeSymbol UnwrapTask(ITypeSymbol type) =>
        type is INamedTypeSymbol { TypeArguments: [var answer] } task && task.OriginalDefinition.Is("System.Threading.Tasks.Task`1") ? answer : type;

    static ITypeSymbol? RowType(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => array.ElementType,
        INamedTypeSymbol { TypeArguments: [var item] } enumerable when enumerable.Is("System.Collections.Generic.IEnumerable`1") => item,
        _ => null
    };

    static IMethodSymbol? CalledMethod(InvocationExpressionSyntax call, SemanticModel model)
    {
        if (call.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } ||
            !string.Equals(receiver.Identifier.ValueText, "_scenario", StringComparison.Ordinal) ||
            call.ArgumentList.Arguments.Count is < 1 or > 2 || call.ArgumentList.Arguments.Any(argument => argument.NameColon is not null) ||
            model.GetSymbolInfo(call).Symbol is not IMethodSymbol { ContainingType.TypeArguments: [var scenarioModel] })
        {
            return null;
        }

        return NamedQuery(call.ArgumentList.Arguments[0].Expression, model, scenarioModel);
    }

    static IMethodSymbol? NamedQuery(ExpressionSyntax expression, SemanticModel model, ITypeSymbol scenarioModel)
    {
        if (expression is not InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax target }] } named ||
            model.GetOperation(named) is not INameOfOperation ||
            model.GetSymbolInfo(target.Expression).Symbol is not INamedTypeSymbol readModel ||
            !SymbolEqualityComparer.Default.Equals(scenarioModel, readModel))
        {
            return null;
        }

        // The host dispatches by the method name; it does not select among overloads by the caller's argument values.
        return readModel.GetMembers(target.Name.Identifier.ValueText).OfType<IMethodSymbol>().ToArray() is [var method] ? method : null;
    }

    static Dictionary<string, ExpressionSyntax>? Initializers(InvocationExpressionSyntax call, SemanticModel model)
    {
        var values = new Dictionary<string, ExpressionSyntax>(StringComparer.Ordinal);
        if (call.ArgumentList.Arguments.Count == 1)
        {
            return values;
        }

        if (ArgumentInitializer(call.ArgumentList.Arguments[1].Expression, model) is not { } initializer)
        {
            return null;
        }

        foreach (var expression in initializer.Expressions)
        {
            if (!AddAssignment(values, expression))
            {
                return null;
            }
        }

        return values;
    }

    static InitializerExpressionSyntax? ArgumentInitializer(ExpressionSyntax expression, SemanticModel model) =>
        expression is ObjectCreationExpressionSyntax { Initializer: { } initializer } creation &&
        creation.ArgumentList is not { Arguments.Count: > 0 } &&
        model.GetSymbolInfo(creation).Symbol is IMethodSymbol constructor && constructor.ContainingType.Is(RenderedQueryScenario.ArgumentsType)
            ? initializer
            : null;

    static bool AddAssignment(Dictionary<string, ExpressionSyntax> values, ExpressionSyntax expression) =>
        expression is AssignmentExpressionSyntax
        {
            RawKind: (int)SyntaxKind.SimpleAssignmentExpression,
            Left: ImplicitElementAccessSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax key }] },
            Right: var value
        } && key.IsKind(SyntaxKind.StringLiteralExpression) && values.TryAdd(key.Token.ValueText, value);

    string? MarkedArgument(QueryCall action, QueryMatch query)
    {
        var marked = new SpecificationMarkedValues(models);
        if (!marked.LeavesOut || Initializers(action.Call, action.Model) is not { } initializers)
        {
            return null;
        }

        var properties = query.Application.ReadModel.DeclaredProperties();
        foreach (var parameter in query.Application.Method.Parameters.Where(QueryReader.IsInput))
        {
            if (!initializers.TryGetValue(parameter.Name, out var expression))
            {
                continue;
            }

            var key = properties.FirstOrDefault(property =>
                string.Equals(_naming.ToPropertyName(property.Name), _naming.ToPropertyName(parameter.Name), StringComparison.Ordinal) &&
                SymbolEqualityComparer.Default.Equals(property.Type, parameter.Type));
            if (marked.Refusal(parameter.Name, expression, action.Model, parameter.Type, key) is { } refusal)
            {
                return refusal;
            }
        }

        return null;
    }

    QueryCall? ReadCall(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences is [var reference] && reference.GetSyntax() is ClassDeclarationSyntax declaration &&
        models.For(declaration.SyntaxTree) is { } model && RenderedQueryScenario.Find(declaration, "Because") is { } because &&
        RenderedQueryScenario.CallIn(because, model) is { } call ? new(declaration, model, call) : null;

    QueryMatch? Match(InvocationExpressionSyntax call, SemanticModel model, string slice)
    {
        if (CalledMethod(call, model) is not { } method)
        {
            return null;
        }

        var name = _naming.ToDeclarationName(method.Name);
        return catalog.Where(entry => string.Equals(entry.ReadModel.Namespace(), slice, StringComparison.Ordinal) &&
            string.Equals(_naming.ToDeclarationName(entry.Method.Name), name, StringComparison.Ordinal)).ToArray() is [var entry] &&
            DotNetMethodSignatures.Matches(method, entry.Signature)
            ? new(method, entry)
            : null;
    }

    List<PropertyMappingModel>? Arguments(QueryCall action, QueryMatch query)
    {
        if (Initializers(action.Call, action.Model) is not { } initializers)
        {
            return null;
        }

        var arguments = new List<PropertyMappingModel>();
        foreach (var parameter in query.Application.Method.Parameters.Where(QueryReader.IsInput))
        {
            if (!BindArgument(arguments, initializers, parameter, query.Method, action.Model))
            {
                return null;
            }
        }

        return initializers.Count == 0 && HasDistinctNames(query.Application.Method) ? arguments : null;
    }

    bool HasDistinctNames(IMethodSymbol method) => !method.Parameters.Where(QueryReader.IsInput)
        .GroupBy(parameter => _naming.ToPropertyName(parameter.Name), StringComparer.Ordinal)
        .Any(group => group.Skip(1).Any());

    bool BindArgument(
        List<PropertyMappingModel> arguments,
        Dictionary<string, ExpressionSyntax> initializers,
        IParameterSymbol parameter,
        IMethodSymbol method,
        SemanticModel model)
    {
        if (!initializers.Remove(parameter.Name, out var expression))
        {
            return parameter is { HasExplicitDefaultValue: true, ExplicitDefaultValue: null };
        }

        if (ReadValue(expression, model, parameter, method) is not { } value)
        {
            return false;
        }

        arguments.Add(new(parameter.Name, value));
        return true;
    }

    LiteralSource? ReadValue(ExpressionSyntax expression, SemanticModel model, IParameterSymbol parameter, IMethodSymbol method)
    {
        var localType = method.Parameters[parameter.Ordinal].Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        var applicationType = parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
        var value = _sources.ReadQueryLiteral(expression, model, localType, applicationType);
        return value?.Value is string text && !IsExactText(text) ? null : value;
    }

    bool CanState(SpecificationQueryOutcome outcome) =>
        outcome is not SpecificationQueryOutcome.Error { Message: { } message } || IsExactText(message);

    bool IsExactText(string text) => text.IsNormalized() && !text.Contains('\\', StringComparison.Ordinal) &&
        string.Equals(_naming.ToStringLiteral(text), text, StringComparison.Ordinal);

    sealed record QueryCall(ClassDeclarationSyntax Source, SemanticModel Model, InvocationExpressionSyntax Call);

    sealed record QueryMatch(IMethodSymbol Method, SpecificationQueryCatalog.Entry Application);
}
