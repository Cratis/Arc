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
            if (!CollectFrom(handler, command, eventType, constructions))
            {
                return [];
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
                    EventProperty = ArcSpecificationFacts.PropertyName(name),
                    SourceKind = EventPropertySourceKind.CommandProperty,
                    SourceProperty = ArcSpecificationFacts.PropertyName(constructions[0][name])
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

    /// <summary>
    /// Finds the positional property a parameter fills; only its own parameter does, whatever another constructor calls its parameters.
    /// </summary>
    /// <param name="parameter">The constructor parameter.</param>
    /// <param name="properties">The properties of the constructed type.</param>
    /// <returns>The filled property, or <see langword="null"/>.</returns>
    static IPropertySymbol? FilledBy(IParameterSymbol parameter, IPropertySymbol[] properties) =>
        parameter.DeclaringSyntaxReferences is [var declaration]
            ? properties.FirstOrDefault(property => ReactionMappings.IsPositional(property) &&
                property.DeclaringSyntaxReferences.Any(_ => _.SyntaxTree == declaration.SyntaxTree && _.Span == declaration.Span))
            : null;

    static bool CouldCarry(ITypeSymbol type, INamedTypeSymbol eventType) =>
        type.TypeKind is TypeKind.Interface or TypeKind.Dynamic or TypeKind.TypeParameter ||
        type.SpecialType == SpecialType.System_Object ||
        IsOrDerivesFrom(type, eventType) ||
        HandlerBodies.EventTypesIn(type).Any(carried => DeclaredTypeIdentity.IsSame(carried, eventType));

    static bool IsOrDerivesFrom(ITypeSymbol type, INamedTypeSymbol eventType)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            if (DeclaredTypeIdentity.IsSame(current, eventType))
            {
                return true;
            }
        }

        return false;
    }

    static bool IsStored(IPropertySymbol property) => !ReactionMappings.IsPartial(property) && property.DeclaringSyntaxReferences.All(reference =>
        reference.GetSyntax() is PropertyDeclarationSyntax { ExpressionBody: null, AccessorList: { } accessors } &&
        accessors.Accessors.All(accessor => accessor is { Body: null, ExpressionBody: null }));

    /// <summary>
    /// Determines whether a handler cannot change the value a property holds without assigning the property.
    /// </summary>
    /// <param name="type">The property type.</param>
    /// <returns><see langword="true"/> for text, a value without references, and a concept over either.</returns>
    static bool IsImmutable(ITypeSymbol type) =>
        type.SpecialType == SpecialType.System_String ||
        type.IsUnmanagedType ||
        (type.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [var backing] } && IsImmutable(backing));

    /// <summary>
    /// Determines whether a conversion could turn a value that carries no event into one.
    /// </summary>
    /// <param name="converts">The conversion operator.</param>
    /// <param name="eventType">The event type.</param>
    /// <returns><see langword="true"/> unless the operator cannot give the event, or only wraps its operand in a result.</returns>
    static bool CouldConstruct(IMethodSymbol converts, INamedTypeSymbol eventType) =>
        CouldCarry(converts.ReturnType, eventType) && !converts.ContainingType.Is("Cratis.Monads.Result`2");

    bool CollectFrom(IMethodSymbol handler, INamedTypeSymbol command, INamedTypeSymbol eventType, List<Dictionary<string, string>> constructions)
    {
        if (HandlerBodies.Of(handler).ToArray() is not [var body] || models.For(body.SyntaxTree) is not { } model)
        {
            return false;
        }

        var handling = new Handling(model, command, body, eventType);
        return ReturnedBy(body).All(returned => Collect(returned, handling, constructions));
    }

    bool Collect(ExpressionSyntax expression, Handling handling, List<Dictionary<string, string>> constructions)
    {
        bool All(IEnumerable<ExpressionSyntax> expressions) =>
            expressions.All(item => Collect(item, handling, constructions));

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

        var type = handling.Model.GetTypeInfo(expression).Type;
        if (expression is BaseObjectCreationExpressionSyntax creation && type is INamedTypeSymbol created &&
            DeclaredTypeIdentity.IsSame(created, handling.Event))
        {
            constructions.Add(Mappings(creation, handling));
            return true;
        }

        var conversion = handling.Model.GetConversion(expression);
        return (type is null || !CouldCarry(type, handling.Event)) &&
            !(conversion.MethodSymbol is { } converts && CouldConstruct(converts, handling.Event));
    }

    Dictionary<string, string> Mappings(BaseObjectCreationExpressionSyntax creation, Handling handling)
    {
        var mappings = new Dictionary<string, string>(StringComparer.Ordinal);
        if (handling.Model.GetOperation(creation) is not IObjectCreationOperation { Constructor: { } constructor } operation)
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
            AddArgument(argument, properties, handling, mappings);
        }

        foreach (var initialized in creation.Initializer?.Expressions ?? [])
        {
            if (initialized is not AssignmentExpressionSyntax assignment ||
                handling.Model.GetSymbolInfo(assignment.Left).Symbol is not IPropertySymbol assigned)
            {
                return [];
            }

            AddAssignment(assigned.Name, assignment.Right, properties, handling, mappings);
        }

        return mappings;
    }

    void AddArgument(IArgumentOperation argument, IPropertySymbol[] properties, Handling handling, Dictionary<string, string> mappings)
    {
        if (argument is { ArgumentKind: ArgumentKind.Explicit, Syntax: ArgumentSyntax { Expression: var value }, Parameter: { } parameter } &&
            FilledBy(parameter, properties) is { } filled &&
            CommandProperty(value, handling) is { } source)
        {
            mappings[filled.Name] = source;
        }
    }

    /// <summary>
    /// Applies an initializer assignment, which runs after the constructor and so replaces whatever the argument gave.
    /// </summary>
    /// <param name="name">The assigned property name.</param>
    /// <param name="value">The assigned expression.</param>
    /// <param name="properties">The properties of the constructed type.</param>
    /// <param name="handling">The handler body being read.</param>
    /// <param name="mappings">The mappings read so far.</param>
    void AddAssignment(string name, ExpressionSyntax value, IPropertySymbol[] properties, Handling handling, Dictionary<string, string> mappings)
    {
        mappings.Remove(name);
        if (properties.FirstOrDefault(property => property.Name == name) is { } property &&
            (ReactionMappings.IsPositional(property) || ReactionMappings.IsAutomatic(property)) &&
            CommandProperty(value, handling) is { } source)
        {
            mappings[name] = source;
        }
    }

    /// <summary>
    /// Reads the command property an expression passes on unchanged.
    /// </summary>
    /// <remarks>
    /// A scenario project may see the command through its own reference, whose symbols differ from those the handler body
    /// resolves to, so the property is matched by declaring type and name rather than by symbol.
    /// </remarks>
    /// <param name="expression">The value given to the event property.</param>
    /// <param name="handling">The handler body being read.</param>
    /// <returns>The property name, or <see langword="null"/> when the value is anything else.</returns>
    string? CommandProperty(ExpressionSyntax expression, Handling handling) =>
        handling.Model.GetConversion(expression).IsIdentity &&
        handling.Model.GetOperation(expression) is IPropertyReferenceOperation
        {
            Instance: IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance },
            Property: var property
        } &&
        IsImmutable(property.Type) &&
        DeclaredTypeIdentity.IsSame(property.ContainingType, handling.Command) &&
        handling.Command.DeclaredProperties().Any(declared => declared.Name == property.Name) &&
        (ReactionMappings.IsPositional(property) || (property.SetMethod is { IsInitOnly: true } && IsStored(property))) &&
        CommandAuthoringReader.IsUnchanged(property, handling.Body, handling.Model)
            ? property.Name
            : null;

    sealed record Handling(SemanticModel Model, INamedTypeSymbol Command, SyntaxNode Body, INamedTypeSymbol Event);
}
