// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Screenplay.Analysis.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Projections;

/// <summary>
/// Expands static builder helpers without running user code. Only a returned chain on the caller's builder and
/// compile-time arguments can be substituted into the projection.
/// </summary>
/// <param name="model">The semantic model of the call-site tree.</param>
/// <param name="builder">The block's builder parameter.</param>
internal sealed class FluentBuilderHelpers(SemanticModel model, IParameterSymbol? builder)
{
    const int MaximumDepth = 16;

    /// <summary>
    /// Resolves one chain in source order, replacing a helper at its head with the calls it returns.
    /// </summary>
    /// <param name="chain">The outermost call in the chain.</param>
    /// <param name="calls">The calls with their originating models and substituted constant values.</param>
    /// <returns>Whether the chain could be read without dropping a helper.</returns>
    internal bool TryExpand(InvocationExpressionSyntax chain, List<Call> calls) =>
        Append(chain, new(model, builder, [], new Dictionary<IParameterSymbol, string>(SymbolEqualityComparer.Default)), calls);

    static bool Append(InvocationExpressionSyntax chain, Frame frame, List<Call> calls)
    {
        var sequence = InvocationChain.Sequence(chain);
        if (!IsHelperCall(sequence[0], frame))
        {
            return AppendFluentCalls(sequence, frame, calls);
        }

        return TryBind(sequence[0], frame, out var body, out var inner) &&
            Append(body, inner, calls) && AppendFluentCalls(sequence.Skip(1), frame, calls);
    }

    static bool IsHelperCall(InvocationExpressionSyntax head, Frame frame) =>
        !(head.Expression is MemberAccessExpressionSyntax member && frame.IsBuilder(member.Expression)) &&
        (frame.IsHelper || PassesBuilder(head, frame));

    static bool AppendFluentCalls(IEnumerable<InvocationExpressionSyntax> sequence, Frame frame, List<Call> calls)
    {
        foreach (var call in sequence)
        {
            string? constant = null;
            if (frame.IsHelper && !TryReadFluentCall(call, frame, out constant))
            {
                return false;
            }

            calls.Add(new(call, frame.Model, constant));
        }

        return true;
    }

    static bool TryReadFluentCall(InvocationExpressionSyntax call, Frame frame, out string? constant)
    {
        constant = null;
        if (frame.Model.GetSymbolInfo(call).Symbol is not IMethodSymbol { IsStatic: false } method ||
            method.ContainingNamespace.ToDisplayString() != "Cratis.Chronicle.Projections")
        {
            return false;
        }

        if (method.Name == "ToValue" || method.Name == "UsingConstantKey")
        {
            constant = frame.Constant(InvocationChain.ArgumentOf(call));

            return constant is not null;
        }

        return HasSupportedSelector(method.Name, call, frame.Model);
    }

    static bool HasSupportedSelector(string name, InvocationExpressionSyntax call, SemanticModel model) => name switch
    {
        "ToEventSourceId" or "ExcludeChildProjections" => true,
        "UsingCompositeKey" => FluentCompositeKeys.Read(call, model) is not null,
        FluentMappings.Set or FluentMappings.Add or FluentMappings.Subtract or
            "To" or "With" or "ToEventContextProperty" or "Increment" or "Decrement" or "Count" or
            "UsingKey" or "UsingKeyFromContext" or "UsingParentKey" or "On" => ProjectionPaths.Read(InvocationChain.ArgumentOf(call)) is not null,
        _ => false
    };

    static bool PassesBuilder(InvocationExpressionSyntax call, Frame frame) =>
        frame.Builder is not null && call.ArgumentList.Arguments.Any(argument =>
            argument.Expression.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(frame.IsBuilder));

    static bool TryBind(
        InvocationExpressionSyntax call,
        Frame outer,
        [NotNullWhen(true)] out InvocationExpressionSyntax? body,
        [NotNullWhen(true)] out Frame? inner)
    {
        body = null;
        inner = null;
        if (outer.Model.GetOperation(call) is not IInvocationOperation { TargetMethod: { IsStatic: true } target } invocation)
        {
            return false;
        }

        var method = target.OriginalDefinition;
        if (outer.HasVisited(method) || SourceOf(method, outer.Model.Compilation) is not { } declaration)
        {
            return false;
        }

        body = BodyOf(declaration);
        if (body is null)
        {
            return false;
        }

        inner = BindArguments(invocation, method, outer, outer.Model.Compilation.GetSemanticModel(body.SyntaxTree));

        return inner is not null;
    }

    static SyntaxNode? SourceOf(IMethodSymbol method, Compilation compilation) =>
        method.DeclaringSyntaxReferences is [var reference] && compilation.ContainsSyntaxTree(reference.SyntaxTree) ? reference.GetSyntax() : null;

    static Frame? BindArguments(IInvocationOperation invocation, IMethodSymbol method, Frame outer, SemanticModel model)
    {
        IParameterSymbol? builderParameter = null;
        var constants = new Dictionary<IParameterSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var argument in invocation.Arguments)
        {
            if (argument is not { Parameter: { RefKind: RefKind.None } parameter, ArgumentKind: not ArgumentKind.ParamArray })
            {
                return null;
            }

            var original = method.Parameters[parameter.Ordinal];
            if (builderParameter is null && outer.PassesBuilder(argument))
            {
                builderParameter = original;
            }
            else if (outer.Constant(argument) is { } constant)
            {
                constants.Add(original, constant);
            }
            else
            {
                return null;
            }
        }

        return builderParameter is null ? null : new(model, builderParameter, [.. outer.Helpers, method], constants);
    }

    static InvocationExpressionSyntax? BodyOf(SyntaxNode declaration) => declaration switch
    {
        MethodDeclarationSyntax { ExpressionBody.Expression: InvocationExpressionSyntax expression } => expression,
        MethodDeclarationSyntax { Body.Statements: [ReturnStatementSyntax { Expression: InvocationExpressionSyntax expression }] } => expression,
        LocalFunctionStatementSyntax { ExpressionBody.Expression: InvocationExpressionSyntax expression } => expression,
        LocalFunctionStatementSyntax { Body.Statements: [ReturnStatementSyntax { Expression: InvocationExpressionSyntax expression }] } => expression,
        _ => null
    };

    /// <summary>
    /// One fluent call, still in its original syntax tree, with a constant bound by its helper when applicable.
    /// </summary>
    /// <param name="Syntax">The original call syntax.</param>
    /// <param name="Model">The model of the tree declaring the call.</param>
    /// <param name="Constant">The rendered constant when the helper supplied one.</param>
    internal sealed record Call(InvocationExpressionSyntax Syntax, SemanticModel Model, string? Constant);

    sealed record Frame(SemanticModel Model, IParameterSymbol? Builder, IMethodSymbol[] Helpers, IReadOnlyDictionary<IParameterSymbol, string> Constants)
    {
        internal bool IsHelper => Helpers.Length > 0;

        internal bool HasVisited(IMethodSymbol method) =>
            Helpers.Length >= MaximumDepth || Helpers.Contains(method, SymbolEqualityComparer.Default);

        internal bool IsBuilder(ExpressionSyntax expression) =>
            Builder is not null && SymbolEqualityComparer.Default.Equals(Builder, Model.GetSymbolInfo(expression).Symbol);

        internal bool PassesBuilder(IArgumentOperation argument) => argument.Syntax is ArgumentSyntax syntax && IsBuilder(syntax.Expression);

        internal string? Constant(IArgumentOperation argument) => argument.Syntax is ArgumentSyntax syntax
            ? Constant(syntax.Expression)
            : argument.Value.ConstantValue is { HasValue: true } value ? Format(value.Value, argument.Value.Type) : null;

        internal string? Constant(ExpressionSyntax? expression)
        {
            if (expression is null)
            {
                return null;
            }

            return Model.GetSymbolInfo(expression).Symbol switch
            {
                IParameterSymbol parameter when Constants.TryGetValue(parameter, out var constant) => constant,
                IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } member => Enumeration(member),
                _ when Model.GetConstantValue(expression) is { HasValue: true } value => Format(value.Value, Model.GetTypeInfo(expression).Type),
                _ => null
            };
        }

        static string? Format(object? value, ITypeSymbol? type) => type is { TypeKind: TypeKind.Enum }
            ? type.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(field => field.HasConstantValue && Equals(field.ConstantValue, value)) is { } member
                ? Enumeration(member)
                : null
            : ProjectionExpressions.Value(value);

        static string Enumeration(IFieldSymbol member) => ProjectionExpressions.Enumeration(ProjectionPaths.ConvertMember(member.Name));
    }
}
