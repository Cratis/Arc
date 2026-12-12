// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Recognizes the fixed part of a Stage query scenario: empty read-model stores and exactly one awaited call.
/// </summary>
internal static class RenderedQueryScenario
{
    /// <summary>Metadata name of the hosted query's argument dictionary.</summary>
    internal const string ArgumentsType = "Cratis.Arc.Queries.QueryArguments";

    const string ScenarioType = "Cratis.Arc.Testing.Queries.QueryScenario`1";
    const string ResultType = "Cratis.Arc.Queries.QueryResult";
    const string ReadModelsType = "Cratis.Chronicle.ReadModels.IReadModels";

    static readonly MethodDeclarationSyntax _dispose = Method("public void Dispose() => _scenario.Dispose();");

    /// <summary>Checks whether the action calls the hosted query API, independently of the exact rendered shape.</summary>
    /// <param name="because">The action method.</param>
    /// <param name="model">The model resolving calls.</param>
    /// <returns>Whether the action contains a bound hosted query call.</returns>
    internal static bool HasPerformCall(MethodDeclarationSyntax because, SemanticModel model) =>
        because.DescendantNodes(node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax))
            .OfType<InvocationExpressionSyntax>().Any(call => IsPerformCall(call, model));

    /// <summary>Gets the awaited query invocation from the scenario's only action.</summary>
    /// <param name="because">The action method.</param>
    /// <param name="model">The model resolving the method and invocation.</param>
    /// <returns>The call, or null if the action is not in the rendered form.</returns>
    internal static InvocationExpressionSyntax? CallIn(MethodDeclarationSyntax because, SemanticModel model) =>
        because is
        {
            Modifiers: [var modifier],
            AttributeLists.Count: 0,
            ParameterList.Parameters.Count: 0,
            TypeParameterList: null,
            Body.Statements: [ExpressionStatementSyntax
            {
                Expression: AssignmentExpressionSyntax
                {
                    RawKind: (int)SyntaxKind.SimpleAssignmentExpression,
                    Left: IdentifierNameSyntax result,
                    Right: AwaitExpressionSyntax { Expression: InvocationExpressionSyntax call }
                }
            }]
        } && modifier.IsKind(SyntaxKind.AsyncKeyword) &&
        string.Equals(because.Identifier.ValueText, "Because", StringComparison.Ordinal) &&
        string.Equals(result.Identifier.ValueText, "_result", StringComparison.Ordinal) &&
        model.GetDeclaredSymbol(because)?.ReturnType.Is("System.Threading.Tasks.Task") == true && IsPerformCall(call, model)
            ? call
            : null;

    /// <summary>Proves that the fixture sets up only an empty read-model store and disposes its test host.</summary>
    /// <param name="declaration">The scenario declaration.</param>
    /// <param name="readModel">The read model the scenario calls.</param>
    /// <param name="model">The model resolving the scenario.</param>
    /// <param name="assertions">The number of asserted facts.</param>
    /// <returns>Whether the scenario contains exactly the supported members.</returns>
    internal static bool IsExactShell(
        ClassDeclarationSyntax declaration,
        INamedTypeSymbol readModel,
        SemanticModel model,
        int assertions) =>
        declaration.AttributeLists.Count == 0 && declaration.Members.Count == assertions + 5 &&
        model.GetDeclaredSymbol(declaration) is { ContainingType: null, IsAbstract: false, Arity: 0 } type && type.BaseType.Is(WellKnownTypeNames.Specification) &&
        HasFields(type, readModel) && HasEmptyStore(declaration, readModel, model) && DisposesScenario(declaration, model);

    /// <summary>Gets a uniquely declared method by name.</summary>
    /// <param name="declaration">The class to search.</param>
    /// <param name="name">The exact method name.</param>
    /// <returns>The method if unique, or null.</returns>
    internal static MethodDeclarationSyntax? Find(ClassDeclarationSyntax declaration, string name) =>
        declaration.Members.OfType<MethodDeclarationSyntax>().Where(method => string.Equals(method.Identifier.ValueText, name, StringComparison.Ordinal)).ToArray() is [var single]
            ? single
            : null;

    /// <summary>Checks that every invocation resolves to a method declared by a supported type.</summary>
    /// <param name="syntax">The syntax containing the invocations.</param>
    /// <param name="model">The model resolving calls.</param>
    /// <param name="types">The supported types' metadata names.</param>
    /// <returns>Whether all calls have a supported declaration.</returns>
    internal static bool CallsOnly(SyntaxNode syntax, SemanticModel model, params string[] types) =>
        syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().All(call =>
            model.GetSymbolInfo(call).Symbol is IMethodSymbol method &&
            types.Any((method.ReducedFrom ?? method).ContainingType.OriginalDefinition.Is));

    static bool IsPerformCall(InvocationExpressionSyntax call, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol method && method.ContainingType.OriginalDefinition.Is(ScenarioType) &&
        string.Equals(method.Name, "Perform", StringComparison.Ordinal);

    static bool HasFields(INamedTypeSymbol type, INamedTypeSymbol readModel) =>
        type.GetMembers().OfType<IFieldSymbol>().ToArray() is { Length: 2 } &&
        HasField(type, $"readonly QueryScenario<{readModel.Name}> _scenario = new();", "_scenario", ScenarioType) &&
        HasField(type, "QueryResult _result = null!;", "_result", ResultType);

    static bool DisposesScenario(ClassDeclarationSyntax declaration, SemanticModel model) =>
        Find(declaration, "Dispose") is { } dispose && SyntaxFactory.AreEquivalent(dispose, _dispose) &&
        CallsOnly(dispose, model, ScenarioType);

    static bool HasField(INamedTypeSymbol type, string syntax, string name, string fieldType) =>
        type.GetMembers(name) is [IFieldSymbol field] && field.Type is INamedTypeSymbol named && named.OriginalDefinition.Is(fieldType) &&
        field.DeclaringSyntaxReferences is [var reference] && reference.GetSyntax().Parent?.Parent is FieldDeclarationSyntax declaration &&
        SyntaxFactory.AreEquivalent(declaration, SyntaxFactory.ParseMemberDeclaration(syntax));

    static bool HasEmptyStore(ClassDeclarationSyntax declaration, INamedTypeSymbol readModel, SemanticModel model) =>
        Find(declaration, "Establish") is { } establish &&
        SyntaxFactory.AreEquivalent(establish, EmptyStore(readModel.Name)) &&
        CallsOnly(
            establish,
            model,
            "NSubstitute.Substitute",
            "NSubstitute.Arg",
            "NSubstitute.SubstituteExtensions",
            ReadModelsType,
            "System.Threading.Tasks.Task",
            "Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions");

    static MethodDeclarationSyntax EmptyStore(string readModel) => Method(
        "void Establish() { " +
        "var readModels = Substitute.For<IReadModels>(); " +
        $"readModels.GetInstanceById<{readModel}>(Arg.Any<ReadModelKey>(), Arg.Any<ReadModelSessionId?>()).Returns(Task.FromResult<{readModel}>(null!)); " +
        $"readModels.GetInstances<{readModel}>(Arg.Any<EventCount?>()).Returns(Task.FromResult<IEnumerable<{readModel}>>([])); " +
        "_scenario.Services.AddSingleton<IReadModels>(readModels); }");

    static MethodDeclarationSyntax Method(string text) => (MethodDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration(text)!;
}
