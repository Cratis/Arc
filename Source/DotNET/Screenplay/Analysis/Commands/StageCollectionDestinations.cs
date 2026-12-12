// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Recovers all destinations in a directly returned Stage collection of Chronicle event envelopes, or none.
/// </summary>
/// <param name="model">The model binding the returned envelopes.</param>
/// <param name="command">The input owner.</param>
internal sealed class StageCollectionDestinations(SemanticModel model, INamedTypeSymbol command)
{
    /// <summary>Attaches each explicit destination without changing the command's identifier or route.</summary>
    /// <param name="models">The semantic models for the handler.</param>
    /// <param name="request">The command and its already collected productions.</param>
    /// <param name="handlers">The command handlers.</param>
    /// <param name="identifier">The proven command identifier.</param>
    /// <returns>The ordered productions with all destinations proven, or null.</returns>
    internal static IReadOnlyList<ProducesModel>? Read(SemanticModels models, ProducesReadRequest request, IReadOnlyList<IMethodSymbol> handlers, string? identifier)
    {
        if (identifier is null || handlers is not [var handler])
        {
            return null;
        }
        if (!IsCandidate(request, handler) || HandlerBodies.Of(handler).SingleOrDefault() is not CollectionExpressionSyntax collection)
        {
            return null;
        }

        return models.For(collection.SyntaxTree) is { } semanticModel
            ? new StageCollectionDestinations(semanticModel, request.Command).ReadItems(collection, request.Produces, identifier)
            : null;
    }

    static bool IsCandidate(ProducesReadRequest request, IMethodSymbol handler) =>
        !request.GeneratedIdentity && !ReturnedProductionRoutes.DeclaresRoute(request.Command) &&
        request.Command.FindInterface(WellKnownTypeNames.CanProvideEventSourceId) is not null &&
        handler is { Parameters.Length: 0, Arity: 0, ReturnType: INamedTypeSymbol { TypeArguments: [var element] } sequence } &&
        sequence.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T && element.Is(EventWrapperType.MetadataName);

    static bool IsUnrouted(ProducesModel production) => production is
    {
        UsesCommandContext: false, Destination: null, Route: null, CanInline: true,
        UnavailableCondition: null, UnavailableDestination: null
    };

    ProducesModel[]? ReadItems(CollectionExpressionSyntax collection, List<ProducesModel> productions, string identifier)
    {
        if (collection.Elements.Count < 2 || collection.Elements.Count != productions.Count)
        {
            return null;
        }

        var routed = new ProducesModel[productions.Count];
        for (var index = 0; index < routed.Length; index++)
        {
            if (Attach(collection.Elements[index], productions[index]) is not { } production)
            {
                return null;
            }
            routed[index] = production;
        }

        // The properties supplying individual appends cannot imply a different default for the command.
        return routed.Any(item => item.Destination is PropertyPathSource path && path.Path == identifier) ? routed : null;
    }

    ProducesModel? Attach(CollectionElementSyntax element, ProducesModel production)
    {
        if (!IsUnrouted(production) || ReadEnvelope(element) is not { } envelope)
        {
            return null;
        }
        if (production.EventTypeIdentity != EventProducers.IdentityOf(envelope.EventType))
        {
            return null;
        }

        return ReadDestination(envelope.Destination) is { } path
            ? production with { Destination = new PropertyPathSource(path), CanInline = false }
            : null;
    }

    ExplicitEventDestination? ReadEnvelope(CollectionElementSyntax element) => element is ExpressionElementSyntax
    {
        Expression: ObjectCreationExpressionSyntax
        {
            Initializer: null,
            ArgumentList.Arguments: [{ NameColon: null, Expression: IdentifierNameSyntax }, { NameColon: null, Expression: ObjectCreationExpressionSyntax { Initializer: null } }]
        } wrapper
    } ? ExplicitEventDestination.Read(wrapper, model) : null;

    string? ReadDestination(ExpressionSyntax expression) => ConditionReader.IsSnapshotProperty(expression, model)
        ? ProductionValues.Path(expression, model, command, null)
        : null;
}
