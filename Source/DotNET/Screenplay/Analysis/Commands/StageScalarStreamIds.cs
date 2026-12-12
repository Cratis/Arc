// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Recovers the nominal input of Stage's scalar stream-id codecs, without interpreting formatted strings.
/// </summary>
/// <param name="model">The semantic model binding the handler.</param>
/// <param name="command">The command owning the route input.</param>
/// <param name="provenSuccess">The independently proven success return for a list append.</param>
internal sealed class StageScalarStreamIds(SemanticModel model, INamedTypeSymbol command, ReturnStatementSyntax? provenSuccess = null)
{
    /// <summary>
    /// Reads a bound Stage UUID call or the unchanged output of a rejecting Stage text or integer guard.
    /// </summary>
    /// <param name="key">The wrapper's stream id expression.</param>
    /// <param name="model">The semantic model binding the handler.</param>
    /// <param name="command">The command owning the route input.</param>
    /// <param name="definition">The event source definition selected by the wrapper.</param>
    /// <returns>The exact input property, or null when the renderer's shape is not proven.</returns>
    internal static IPropertySymbol? Read(ExpressionSyntax key, SemanticModel model, INamedTypeSymbol command, INamedTypeSymbol? definition) =>
        new StageScalarStreamIds(model, command).ReadKey(key, definition);

    /// <summary>Reads a rendered scalar key, with an optional independently proven list return.</summary>
    /// <param name="key">The wrapper's stream id expression.</param>
    /// <param name="definition">The event source definition selected by the wrapper.</param>
    /// <returns>The exact input property if proven.</returns>
    internal IPropertySymbol? ReadKey(ExpressionSyntax key, INamedTypeSymbol? definition)
    {
        if (definition?.ContainingNamespace is not { Name: "EventSources" } sources ||
            key.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault() is not { } handler)
        {
            return null;
        }

        var call = key as InvocationExpressionSyntax ?? StageStreamIdGuard.Find(key, handler, model, provenSuccess);
        if (call is not { Expression: MemberAccessExpressionSyntax } || Codec(call, model, command, sources) is not { } codec)
        {
            return null;
        }
        if (call.ArgumentList.Arguments[0] is not { NameColon: null, RefKindKeyword.RawKind: 0 } argument ||
            Property(argument.Expression, codec, command, model) is not { } input || !CommandAuthoringReader.IsUnchanged(input, handler, model))
        {
            return null;
        }

        if (key == call)
        {
            return codec == "Uuid" ? input : null;
        }
        return new StageStreamIdGuard(model, provenSuccess is not null).Rejects(call, codec, input.Name) ? input : null;
    }

    static string? Codec(InvocationExpressionSyntax call, SemanticModel model, INamedTypeSymbol command, INamespaceSymbol sources) =>
        call.ArgumentList.Arguments.Count != 0 && model.GetSymbolInfo(call).Symbol is IMethodSymbol method &&
        StageStreamIdCodecs.Matches(method, model, command, sources) ? method.Name : null;

    static IPropertySymbol? Property(ExpressionSyntax expression, string codec, INamedTypeSymbol command, SemanticModel model)
    {
        var value = expression as MemberAccessExpressionSyntax;
        if (DirectInput(value?.Expression ?? expression, model) is not { } property ||
            !SymbolEqualityComparer.Default.Equals(command, property.ContainingType) || !ProductionValues.Portable(property.Type))
        {
            return null;
        }

        return MatchesValue(value, property, codec, model) && ValueConversions.Preserves(expression, model, _ => false) ? property : null;
    }

    static IPropertySymbol? DirectInput(ExpressionSyntax name, SemanticModel model) =>
        name is IdentifierNameSyntax && model.GetSymbolInfo(name).Symbol is IPropertySymbol { IsStatic: false } property ? property : null;

    static bool MatchesValue(MemberAccessExpressionSyntax? value, IPropertySymbol property, string codec, SemanticModel model)
    {
        var concept = property.Type.FindBase(WellKnownTypeNames.ConceptAs);
        if (concept is null)
        {
            return value is null && codec != "TryInteger" && MatchesPrimitive(property.Type, codec);
        }

        return ReadsConceptValue(value, concept, model) && MatchesPrimitive(concept.TypeArguments[0], codec);
    }

    static bool ReadsConceptValue(MemberAccessExpressionSyntax? value, INamedTypeSymbol concept, SemanticModel model) =>
        value is not null && model.GetSymbolInfo(value).Symbol is IPropertySymbol backing && backing.Name == "Value" &&
        SymbolEqualityComparer.Default.Equals(concept, backing.ContainingType);

    static bool MatchesPrimitive(ITypeSymbol primitive, string codec) => codec switch
    {
        "Uuid" => primitive.Is("System.Guid"),
        "TryText" => primitive.SpecialType == SpecialType.System_String,
        "TryInteger" => primitive.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64,
        _ => false
    };
}
