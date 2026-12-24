// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Knows which authored expressions state a value marked as personal or secret data.
/// </summary>
/// <param name="models">The models of every analyzed project.</param>
/// <remarks>
/// The marking can be on a type, or on any constructor, conversion or property the value passes through.
/// </remarks>
internal class ProtectedExpressions(SemanticModels models)
{
    /// <summary>
    /// Determines whether an expression states a protected value.
    /// </summary>
    /// <param name="expression">The authored expression.</param>
    /// <param name="model">The semantic model of the expression.</param>
    /// <returns>True when the value is marked anywhere it passes through.</returns>
    public bool States(ExpressionSyntax expression, SemanticModel model) => States(expression, model, new(SymbolEqualityComparer.Default));

    static bool IsMarked(IParameterSymbol parameter) =>
        parameter.HasAttribute(WellKnownTypeNames.PiiAttribute) ||
        parameter.HasAttribute(WellKnownTypeNames.EncryptedAttribute) ||
        parameter.HasAttribute(WellKnownTypeNames.NotAuditedAttribute);

    static IEnumerable<IPropertySymbol> PropertiesOf(INamedTypeSymbol? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
            {
                yield return property;
            }
        }
    }

    static IEnumerable<IMethodSymbol> ConversionsOf(ExpressionSyntax expression, SemanticModel model)
    {
        if (model.GetConversion(expression) is { IsUserDefined: true, MethodSymbol: { } contextual })
        {
            yield return contextual;
        }

        if (expression is CastExpressionSyntax && model.GetSymbolInfo(expression).Symbol is IMethodSymbol applied)
        {
            yield return applied;
        }
    }

    static bool ReceivesMarked(IMethodSymbol constructor, Func<IPropertySymbol, bool> protects) =>
        constructor.Parameters.Any(IsMarked) || PropertiesOf(constructor.ContainingType).Any(protects);

    bool ReceivesProtected(IMethodSymbol constructor)
    {
        // The value is received by every constructor it is forwarded through, and any of them can mark it.
        // Any property can hold what a constructor receives, whatever it is named, so one marked property marks the value.
        var chain = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        new UuidConstructorForwarding(models).ReadEventSource(constructor, chain);

        return chain.Append(constructor).Any(receiving => ReceivesMarked(receiving, models.ProtectedConcepts.Protects));
    }

    bool States(ExpressionSyntax expression, SemanticModel model, HashSet<ISymbol> followed)
    {
        var protectedConcepts = models.ProtectedConcepts;
        foreach (var node in expression.DescendantNodesAndSelf().OfType<ExpressionSyntax>())
        {
            if (model.GetTypeInfo(node).Type is INamedTypeSymbol type && protectedConcepts.Contains(type))
            {
                return true;
            }

            var symbol = model.GetSymbolInfo(node).Symbol;
            if (symbol is IPropertySymbol property && protectedConcepts.Protects(property))
            {
                return true;
            }

            if (node is BaseObjectCreationExpressionSyntax && symbol is IMethodSymbol constructor && ReceivesProtected(constructor))
            {
                return true;
            }

            if (ConversionsOf(node, model).Any(conversion => ConvertsProtected(conversion, followed)))
            {
                return true;
            }

            if (symbol is IFieldSymbol or ILocalSymbol or IPropertySymbol && followed.Add(symbol) &&
                symbol.DeclaringSyntaxReferences.Select(reference => SpecificationEventSources.DeclaredValueOf(symbol, reference)).OfType<ExpressionSyntax>()
                    .Any(value => models.For(value.SyntaxTree) is { } declaring && States(value, declaring, followed)))
            {
                return true;
            }
        }

        return false;
    }

    bool ConvertsProtected(IMethodSymbol conversion, HashSet<ISymbol> followed)
    {
        var declared = models.SourceOf(conversion) ?? conversion;

        return (declared.ReturnType is INamedTypeSymbol type && models.ProtectedConcepts.Contains(type)) || declared.Parameters.Any(IsMarked) ||
            (followed.Add(declared) &&
                declared.DeclaringSyntaxReferences.Select(reference => ValuePreservingConversions.ReturnedExpression(reference.GetSyntax())).OfType<ExpressionSyntax>()
                    .Any(returned => models.For(returned.SyntaxTree) is { } declaring && States(returned, declaring, followed)));
    }
}
