// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Follows constructor initializers that preserve their generation primitive unchanged.
/// </summary>
/// <param name="models">The models resolving constructor syntax.</param>
internal class UuidConstructorForwarding(SemanticModels models)
{
    /// <summary>
    /// Proves a constructor's forwarding chain without revisiting constructors.
    /// </summary>
    /// <param name="constructor">The constructor to follow.</param>
    /// <param name="visited">The constructors already followed.</param>
    /// <returns>Whether the primitive reaches the framework base unchanged.</returns>
    public bool Read(IMethodSymbol constructor, ISet<IMethodSymbol> visited) => Read(constructor, visited, eventSource: false);

    /// <summary>
    /// Proves that an argument passes the original text parameter directly to the framework's UUID parser.
    /// </summary>
    /// <param name="expression">The constructor argument.</param>
    /// <param name="parameter">The parameter the expression must forward.</param>
    /// <param name="model">The model resolving the argument and its conversion.</param>
    /// <returns>Whether it forms the UUID from the unchanged text without another conversion.</returns>
    internal static bool ParsesUnchangedText(ExpressionSyntax expression, IParameterSymbol parameter, SemanticModel model) =>
        expression is InvocationExpressionSyntax or ObjectCreationExpressionSyntax &&
        UuidComparisonOperands.TextArgument(expression, model) is { } text && IsUnchangedArgument(text, parameter, model) &&
        model.GetConversion(expression).IsIdentity;

    /// <summary>
    /// Proves constructor forwarding for a scalar occurrence source, trusting the framework's metadata.
    /// </summary>
    /// <param name="constructor">The constructor to follow.</param>
    /// <returns>Whether the argument reaches the concept's backing value unchanged.</returns>
    internal bool ReadEventSource(IMethodSymbol constructor) =>
        ReadEventSource(constructor, new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default));

    /// <summary>
    /// Proves constructor forwarding for a scalar occurrence source, and collects every constructor the value passes.
    /// </summary>
    /// <param name="constructor">The constructor to follow.</param>
    /// <param name="visited">The authored constructors followed, in which the value is received.</param>
    /// <returns>Whether the argument reaches the concept's backing value unchanged.</returns>
    internal bool ReadEventSource(IMethodSymbol constructor, ISet<IMethodSymbol> visited) => Read(constructor, visited, eventSource: true);

    static bool IsEventSourcePrimitive(ITypeSymbol type) => IsGenerationPrimitive(type) ||
        type.SpecialType is SpecialType.System_Boolean or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal or
            SpecialType.System_UInt32 or SpecialType.System_UInt64 or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Byte or SpecialType.System_SByte;

    static bool IsGenerationPrimitive(ITypeSymbol type) => type.Is("System.Guid") || DateComparisonOperands.Primitive(type) is not null || type.SpecialType is SpecialType.System_String or SpecialType.System_Int64 or SpecialType.System_Int32;

    static bool IsTrustedEventSource(IMethodSymbol constructor) => constructor.ContainingType.Is(WellKnownTypeNames.EventSourceId) ||
        (constructor.DeclaringSyntaxReferences.Length == 0 && constructor.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal));

    static IParameterSymbol? PrimitiveParameter(IMethodSymbol constructor, bool eventSource) =>
        constructor.Parameters is [var parameter] && (eventSource ? IsEventSourcePrimitive(parameter.Type) : IsGenerationPrimitive(parameter.Type)) ? parameter : null;

    static bool IsFrameworkBase(INamedTypeSymbol type) => IsConceptBase(type) && type.ContainingAssembly.Name.StartsWith("Cratis.", StringComparison.Ordinal);

    static bool IsConceptBase(INamedTypeSymbol type) => type.Is(WellKnownTypeNames.ConceptAs) || type.Is(WellKnownTypeNames.EventSourceIdOfT);

    static SyntaxNode? InitializerOf(SyntaxNode declaration) => declaration switch
    {
        RecordDeclarationSyntax record => record.BaseList?.Types.OfType<PrimaryConstructorBaseTypeSyntax>().SingleOrDefault(),
        ConstructorDeclarationSyntax { Body: null or { Statements.Count: 0 }, ExpressionBody: null } constructor => constructor.Initializer,
        _ => null
    };

    static ArgumentListSyntax? ArgumentsOf(SyntaxNode initializer) => initializer switch
    {
        PrimaryConstructorBaseTypeSyntax primary => primary.ArgumentList,
        ConstructorInitializerSyntax constructor => constructor.ArgumentList,
        _ => null
    };

    static bool IsUnchangedArgument(ExpressionSyntax expression, IParameterSymbol parameter, SemanticModel model)
    {
        if (expression.DescendantNodesAndSelf().Any(node => node is CastExpressionSyntax))
        {
            return false;
        }

        return model.GetConversion(expression).IsIdentity &&
            SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(MappingSourceReader.Unwrap(expression)).Symbol, parameter);
    }

    static bool ForwardsArgument(ExpressionSyntax expression, IParameterSymbol parameter, SemanticModel model, bool eventSource) =>
        IsUnchangedArgument(expression, parameter, model) || (eventSource && ParsesUnchangedText(expression, parameter, model));

    IMethodSymbol ResolveConstructor(IMethodSymbol constructor, bool eventSource) => eventSource || constructor.DeclaringSyntaxReferences.Length > 0
        ? models.SourceOf(constructor) ?? constructor
        : constructor;

    bool Read(IMethodSymbol constructor, ISet<IMethodSymbol> visited, bool eventSource)
    {
        constructor = ResolveConstructor(constructor, eventSource);
        if (!visited.Add(constructor))
        {
            return false;
        }
        if (eventSource && IsTrustedEventSource(constructor))
        {
            return true;
        }
        if (PrimitiveParameter(constructor, eventSource) is not { } parameter)
        {
            return false;
        }
        if (IsFrameworkBase(constructor.ContainingType))
        {
            return true;
        }

        return constructor.DeclaringSyntaxReferences.Any(reference => ForwardsFrom(InitializerOf(reference.GetSyntax()), parameter, visited, eventSource));
    }

    bool ForwardsFrom(SyntaxNode? initializer, IParameterSymbol parameter, ISet<IMethodSymbol> visited, bool eventSource)
    {
        if (initializer is null || models.For(initializer.SyntaxTree) is not { } model)
        {
            return false;
        }
        if (ArgumentsOf(initializer)?.Arguments is not [var argument])
        {
            return false;
        }
        if (!ForwardsArgument(argument.Expression, parameter, model, eventSource))
        {
            return false;
        }

        return model.GetSymbolInfo(initializer).Symbol is IMethodSymbol target && Read(target, visited, eventSource);
    }
}
