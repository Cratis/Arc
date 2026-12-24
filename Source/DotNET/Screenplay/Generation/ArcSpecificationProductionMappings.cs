// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Reactors;
using Cratis.Screenplay.Generation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Generation;

/// <summary>
/// Proves which command properties a command handler puts into the events it constructs.
/// </summary>
/// <param name="models">The semantic models resolving source declarations.</param>
/// <remarks>
/// A property is mapped only when every event of the type the handler can return is constructed in the handler, and
/// each construction gives the property the same unchanged command property.
/// </remarks>
internal sealed class ArcSpecificationProductionMappings(SemanticModels models)
{
    /// <summary>
    /// Reads the proven mappings of one event.
    /// </summary>
    /// <param name="command">The source declaration of the command.</param>
    /// <param name="handlers">The handlers returning the event.</param>
    /// <param name="eventType">The event type.</param>
    /// <returns>The proven mappings in the order the event declares its properties, empty when none is proven.</returns>
    public IReadOnlyList<EventPropertyMapping> Read(INamedTypeSymbol command, IEnumerable<IMethodSymbol> handlers, INamedTypeSymbol eventType)
    {
        var constructions = new List<Dictionary<string, string>>();
        foreach (var handler in handlers)
        {
            var bodies = HandlerBodies.Of(handler).ToArray();
            if (bodies is not [var body] || models.For(body.SyntaxTree) is not { } model)
            {
                return [];
            }

            foreach (var returned in ReturnedBy(body))
            {
                if (!Collect(returned, model, command, body, eventType, constructions))
                {
                    return [];
                }
            }
        }

        if (constructions.Count == 0)
        {
            return [];
        }

        return
        [
            .. eventType.DeclaredProperties()
                .Select(property => property.Name)
                .Where(name => constructions[0].TryGetValue(name, out var source) &&
                    constructions.TrueForAll(other => other.GetValueOrDefault(name) == source))
                .Select(name => new EventPropertyMapping
                {
                    EventProperty = name,
                    SourceKind = EventPropertySourceKind.CommandProperty,
                    SourceProperty = constructions[0][name]
                })
        ];
    }

    static IEnumerable<ExpressionSyntax> ReturnedBy(SyntaxNode body)
    {
        if (body is ExpressionSyntax expression)
        {
            return [expression];
        }

        return body.DescendantNodes(node => node is not (LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax))
            .Select(node => node switch
            {
                ReturnStatementSyntax statement => statement.Expression,
                YieldStatementSyntax statement => statement.Expression,
                _ => null
            })
            .OfType<ExpressionSyntax>();
    }

    static bool CouldCarry(ITypeSymbol type, INamedTypeSymbol eventType) =>
        type.TypeKind is TypeKind.Interface or TypeKind.Dynamic or TypeKind.TypeParameter ||
        type.SpecialType == SpecialType.System_Object ||
        (type is INamedTypeSymbol named && DeclaredTypeIdentity.IsSame(named, eventType)) ||
        HandlerBodies.EventTypesIn(type).Any(carried => DeclaredTypeIdentity.IsSame(carried, eventType));

    static bool IsStored(IPropertySymbol property) => property.DeclaringSyntaxReferences.All(reference =>
        reference.GetSyntax() is PropertyDeclarationSyntax { ExpressionBody: null, AccessorList: { } accessors } &&
        accessors.Accessors.All(accessor => accessor is { Body: null, ExpressionBody: null }));

    bool Collect(
        ExpressionSyntax expression,
        SemanticModel model,
        INamedTypeSymbol command,
        SyntaxNode body,
        INamedTypeSymbol eventType,
        List<Dictionary<string, string>> constructions)
    {
        bool All(IEnumerable<ExpressionSyntax> expressions) =>
            expressions.All(item => Collect(item, model, command, body, eventType, constructions));

        switch (expression)
        {
            case ParenthesizedExpressionSyntax parenthesized:
                return All([parenthesized.Expression]);
            case ConditionalExpressionSyntax conditional:
                return All([conditional.WhenTrue, conditional.WhenFalse]);
            case SwitchExpressionSyntax choice:
                return All(choice.Arms.Select(arm => arm.Expression));
            case TupleExpressionSyntax tuple:
                return All(tuple.Arguments.Select(argument => argument.Expression));
            case CollectionExpressionSyntax collection:
                return collection.Elements.All(element => element is ExpressionElementSyntax item && All([item.Expression]));
            case ArrayCreationExpressionSyntax { Initializer: { } elements }:
                return All(elements.Expressions);
            case ImplicitArrayCreationExpressionSyntax array:
                return All(array.Initializer.Expressions);
            case ThrowExpressionSyntax:
                return true;
        }

        var type = model.GetTypeInfo(expression).Type;
        if (expression is BaseObjectCreationExpressionSyntax creation && type is INamedTypeSymbol created &&
            DeclaredTypeIdentity.IsSame(created, eventType))
        {
            constructions.Add(Mappings(creation, model, command, body));
            return true;
        }

        var conversion = model.GetConversion(expression);
        return (type is null || !CouldCarry(type, eventType)) &&
            !(conversion.MethodSymbol is { } converts && CouldCarry(converts.ReturnType, eventType));
    }

    Dictionary<string, string> Mappings(BaseObjectCreationExpressionSyntax creation, SemanticModel model, INamedTypeSymbol command, SyntaxNode body)
    {
        var mappings = new Dictionary<string, string>(StringComparer.Ordinal);
        if (model.GetOperation(creation) is not IObjectCreationOperation { Constructor: { } constructor } operation)
        {
            return mappings;
        }

        var constructed = models.SourceOf(constructor.ContainingType);
        if (!ReactionMappings.IsPlain(constructed))
        {
            return mappings;
        }

        var properties = constructed.DeclaredProperties().ToArray();
        foreach (var argument in operation.Arguments)
        {
            // A positional property is filled by its own parameter only, whatever another constructor calls its parameters.
            if (argument.ArgumentKind == ArgumentKind.Explicit &&
                argument.Syntax is ArgumentSyntax { Expression: var value } &&
                argument.Parameter?.DeclaringSyntaxReferences is [var parameter] &&
                properties.FirstOrDefault(property => ReactionMappings.IsPositional(property) &&
                    property.DeclaringSyntaxReferences.Any(_ => _.SyntaxTree == parameter.SyntaxTree && _.Span == parameter.Span)) is { } filled &&
                CommandProperty(value, model, command, body) is { } source)
            {
                mappings[filled.Name] = source;
            }
        }

        foreach (var initialized in creation.Initializer?.Expressions ?? [])
        {
            if (initialized is not AssignmentExpressionSyntax assignment ||
                model.GetSymbolInfo(assignment.Left).Symbol is not IPropertySymbol assigned)
            {
                return [];
            }

            // The initializer runs after the constructor, so it replaces whatever the argument gave.
            mappings.Remove(assigned.Name);
            if (properties.FirstOrDefault(property => property.Name == assigned.Name) is { } property &&
                (ReactionMappings.IsPositional(property) || ReactionMappings.IsAutomatic(property)) &&
                CommandProperty(assignment.Right, model, command, body) is { } source)
            {
                mappings[property.Name] = source;
            }
        }

        return mappings;
    }

    /// <summary>
    /// Reads the command property an expression passes on unchanged.
    /// </summary>
    /// <remarks>
    /// A scenario project may see the command through its own reference, whose symbols differ from those the handler body
    /// resolves to, so the property is matched by declaring type and name rather than by symbol.
    /// </remarks>
    /// <param name="expression">The value given to the event property.</param>
    /// <param name="model">The semantic model of the body.</param>
    /// <param name="command">The command declaration.</param>
    /// <param name="body">The handler body.</param>
    /// <returns>The property name, or <see langword="null"/> when the value is anything else.</returns>
    string? CommandProperty(ExpressionSyntax expression, SemanticModel model, INamedTypeSymbol command, SyntaxNode body) =>
        model.GetConversion(expression).IsIdentity &&
        model.GetOperation(expression) is IPropertyReferenceOperation
        {
            Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance },
            Property: var property
        } &&
        DeclaredTypeIdentity.IsSame(property.ContainingType, command) &&
        command.DeclaredProperties().Any(declared => declared.Name == property.Name) &&
        (ReactionMappings.IsPositional(property) || (property.SetMethod is { IsInitOnly: true } && IsStored(property))) &&
        CommandAuthoringReader.IsUnchanged(property, body, model)
            ? property.Name
            : null;
}
