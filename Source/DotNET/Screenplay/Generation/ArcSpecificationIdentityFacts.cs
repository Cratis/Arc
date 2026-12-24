// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Emission.Types;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;
using Microsoft.CodeAnalysis;

using static Cratis.Arc.Screenplay.Generation.ArcSpecificationFacts;

namespace Cratis.Arc.Screenplay.Generation;

/// <summary>
/// Reads the source evidence needed to bind a scenario's literal event sources.
/// </summary>
/// <param name="context">The analyzed application projects.</param>
/// <param name="models">The semantic models resolving source declarations.</param>
internal sealed class ArcSpecificationIdentityFacts(DotNetAnalysisContext context, SemanticModels models)
{
    static readonly string[] _identifierPrimitives =
    [
        ScreenplayPrimitiveTypes.String,
        ScreenplayPrimitiveTypes.Int,
        ScreenplayPrimitiveTypes.Decimal,
        ScreenplayPrimitiveTypes.Bool,
        ScreenplayPrimitiveTypes.Uuid
    ];

    readonly Dictionary<ArtifactKey, INamedTypeSymbol[]> _producers = [];
    readonly ArcSpecificationProductionMappings _mappings = new(models);

    /// <summary>
    /// Reads the identity evidence of the commands producing a read-model scenario's sourced events.
    /// </summary>
    /// <param name="candidate">The scenario's contribution.</param>
    /// <param name="contributed">The facts every scenario contributes, including the placement of each command.</param>
    /// <returns>The identity evidence, or no facts unless every sourced event has one proven producer the contribution already places.</returns>
    public IReadOnlyList<GenerationFact> ReadProducers(ArcSpecificationFactCandidate candidate, IReadOnlyList<GenerationFact> contributed)
    {
        if (candidate.SourceEvidence is not { } evidence)
        {
            return [];
        }

        var productions = new List<(ArtifactKey CommandKey, INamedTypeSymbol Command, (ArtifactKey Key, INamedTypeSymbol Type) Event)>();
        foreach (var sourced in candidate.SourcedGivenEvents)
        {
            if (ProducersOf(sourced) is not [var command] ||
                !ProvesSource(command, sourced.Type) ||
                ArcSpecificationArtifactFacts.SubjectOf(context, command) is not { } subject)
            {
                return [];
            }

            productions.Add((new() { Subject = subject, Kind = ArtifactKind.Command }, command, sourced));
        }

        GenerationFact[] facts =
        [
            .. productions
                .GroupBy(production => production.CommandKey)
                .SelectMany(group => Read(group.First().Command, group.Key, [.. group.Select(production => production.Event)], evidence))
        ];
        var artifacts = productions.SelectMany(production => new[] { production.CommandKey, production.Event.Key }).Distinct();
        return artifacts.All(artifact => IsEmitted(artifact, contributed, facts)) && facts.OfType<ProductionMappingFact>().All(mapping => IsComplete(mapping, contributed))
            ? facts
            : [];
    }

    /// <summary>
    /// Reads the command's identifier, its productions for the stated events with their property mappings, and their concept declarations.
    /// </summary>
    /// <param name="target">The scenario's command symbol.</param>
    /// <param name="commandKey">The exact command artifact.</param>
    /// <param name="events">The exact event artifacts of steps that state a source.</param>
    /// <param name="evidence">The factory for exact source evidence.</param>
    /// <returns>The identity evidence, or no facts if the command has no readable identifier.</returns>
    public IEnumerable<GenerationFact> Read(
        INamedTypeSymbol target,
        ArtifactKey commandKey,
        IReadOnlyList<(ArtifactKey Key, INamedTypeSymbol Type)> events,
        ArcSpecificationEvidence evidence)
    {
        var command = models.SourceOf(target);
        if (IdentifierOf(command) is not { } property || AuthoredLocation(property) is not { } source)
        {
            yield break;
        }

        var identifier = PropertyName(property.Name);
        yield return new ArtifactMemberRoleFact
        {
            Id = FactId("identifier", commandKey.Subject, identifier),
            Subject = commandKey.Subject,
            Evidence = evidence.For(source, "The command declares this exact event source identifier"),
            Definition = new()
            {
                Member = new() { Artifact = commandKey, Name = identifier },
                Role = ArtifactMemberRoleKind.EventSourceIdentifier
            }
        };

        foreach (var (eventKey, eventType) in events)
        {
            if (ProductionSource(command, eventType) is { } handler)
            {
                var production = new RelationshipKey { Kind = RelationshipKind.Produces, Source = commandKey.Subject, Target = eventKey.Subject };
                yield return new RelationshipFact
                {
                    Id = FactId("produces", commandKey.Subject, eventKey.Subject.Value),
                    Subject = commandKey.Subject,
                    Evidence = evidence.For(handler, "The command handler signature names this event without overriding its event source"),
                    Definition = new() { Key = production }
                };
                yield return new ProductionMappingFact
                {
                    Id = FactId("mapping", commandKey.Subject, eventKey.Subject.Value),
                    Subject = commandKey.Subject,
                    Evidence = evidence.For(handler, "The command handler constructs this event from its own properties"),
                    Definition = new()
                    {
                        Production = production,
                        Mappings = [.. _mappings.Read(command, HandlersOf(command, eventType), models.SourceOf(eventType))]
                    }
                };
            }
        }

        var artifacts = events.Select(item => models.SourceOf(item.Type)).Prepend(command);
        foreach (var fact in ConceptFacts(artifacts, evidence))
        {
            yield return fact;
        }
    }

    /// <summary>
    /// Determines whether the document will state an artifact, because it is placed and every analyzed type it refers to is a represented concept.
    /// </summary>
    /// <param name="artifact">The artifact to look for.</param>
    /// <param name="contributed">The facts already contributed.</param>
    /// <param name="added">The facts about to be contributed.</param>
    /// <returns><see langword="true"/> when the document will state the artifact.</returns>
    /// <remarks>A stated event source must not outlive the command that gives it a type, or the document cannot be bound.</remarks>
    static bool IsEmitted(ArtifactKey artifact, IReadOnlyList<GenerationFact> contributed, IReadOnlyList<GenerationFact> added) =>
        contributed.OfType<ArtifactPlacementFact>().Any(fact => fact.Artifact == artifact) &&
        contributed.OfType<ArtifactFact>().FirstOrDefault(fact => fact.Definition.Key == artifact) is { } declared &&
        declared.Definition.Properties.All(property =>
            property.Type.Subject is not { } type ||
            contributed.Concat(added).OfType<ConceptRepresentationFact>().Any(fact => fact.Definition.Concept == type));

    /// <summary>
    /// Determines whether every property of a produced event is mapped, which the document needs to bind the production.
    /// </summary>
    /// <param name="mapping">The mappings of the production.</param>
    /// <param name="contributed">The facts already contributed, including the event.</param>
    /// <returns><see langword="true"/> when no property is left without a mapping.</returns>
    static bool IsComplete(ProductionMappingFact mapping, IReadOnlyList<GenerationFact> contributed) =>
        contributed.OfType<ArtifactFact>()
            .First(fact => fact.Definition.Key.Kind == ArtifactKind.Event && fact.Definition.Key.Subject == mapping.Definition.Production.Target)
            .Definition.Properties.All(property => property.Type.IsOptional || mapping.Definition.Mappings.Any(_ => _.EventProperty == property.Name));

    static IMethodSymbol[] HandlersOf(INamedTypeSymbol command, INamedTypeSymbol eventType) =>
    [
        .. command.GetMembers(CommandReader.HandleMethod).OfType<IMethodSymbol>()
            .Where(method => method is { MethodKind: MethodKind.Ordinary, IsStatic: false } &&
                HandlerBodies.EventTypesIn(method.ReturnType).Any(produced => DeclaredTypeIdentity.IsSame(produced, eventType)))
    ];

    static bool KeepsCommandContext(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => KeepsCommandContext(array.ElementType),
        INamedTypeSymbol { IsTupleType: true } tuple =>
            tuple.TupleElements.All(element => EventReader.IsEvent(element.Type)) || EventResponseTuples.UsesCommandContext(tuple),
        INamedTypeSymbol named => named.TypeArguments.All(KeepsCommandContext),
        _ => true
    };

    INamedTypeSymbol[] ProducersOf((ArtifactKey Key, INamedTypeSymbol Type) sourced)
    {
        if (!_producers.TryGetValue(sourced.Key, out var producers))
        {
            producers =
            [
                .. ArcSpecificationEventPlacement.ProducersOf(context, sourced.Type)
                    .Union<INamedTypeSymbol>(ArcSpecificationEventPlacement.ConstructorsOf(context, models, sourced.Type), SymbolEqualityComparer.Default)
            ];
            _producers[sourced.Key] = producers;
        }

        return producers;
    }

    bool ProvesSource(INamedTypeSymbol command, INamedTypeSymbol eventType) =>
        IdentifierOf(command) is { } identifier &&
        AuthoredLocation(identifier) is not null &&
        (models.MarkedScenarioValues == MarkedScenarioValues.Keep || !models.ProtectedConcepts.Protects(identifier)) &&
        TypeReference(identifier.Type, context) is var type &&
        (type.Subject is not null || _identifierPrimitives.Contains(type.Name)) &&
        ProductionSource(command, eventType) is not null;

    IPropertySymbol? IdentifierOf(INamedTypeSymbol command)
    {
        var identifier = new CommandIdentifierReader(models, new ScreenplayDiagnostics()).Read(command, command.Name);
        return identifier is null ? null : command.DeclaredProperties().SingleOrDefault(property => property.Name == identifier);
    }

    Location? ProductionSource(INamedTypeSymbol command, INamedTypeSymbol eventType)
    {
        var handlers = HandlersOf(command, eventType);
        return handlers.All(handler => KeepsCommandContext(handler.ReturnType))
            ? FirstLocation(handlers.SelectMany(handler => handler.Locations))
            : null;
    }

    IEnumerable<GenerationFact> ConceptFacts(IEnumerable<INamedTypeSymbol> artifacts, ArcSpecificationEvidence evidence)
    {
        var wrappers = artifacts.SelectMany(artifact => artifact.DeclaredProperties())
            .Select(property => property.Type).OfType<INamedTypeSymbol>()
            .Select(models.SourceOf)
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        return wrappers.SelectMany(wrapper => ConceptFactsFor(wrapper, evidence));
    }

    IReadOnlyList<GenerationFact> ConceptFactsFor(INamedTypeSymbol wrapper, ArcSpecificationEvidence evidence)
    {
        if (wrapper.IsGenericType ||
            wrapper.FindBase(WellKnownTypeNames.ConceptAs) is not { TypeArguments: [var backing] } ||
            context.SubjectForType(wrapper) is not { } subject ||
            AuthoredLocation(wrapper) is not { } source ||
            models.ProtectedConcepts.Contains(wrapper))
        {
            return [];
        }

        return DotNetConceptFacts.Emit(wrapper, backing, subject, evidence.For(source, "The source concept declares this backing type"));
    }

    Location? AuthoredLocation(ISymbol symbol) => FirstLocation(symbol.Locations);

    Location? FirstLocation(IEnumerable<Location> locations) => locations
        .Where(location => location.SourceTree is { } tree && context.Projects.Any(project => project.AuthoredSyntaxTrees.Contains(tree)))
        .OrderBy(location => location.SourceTree!.FilePath, StringComparer.Ordinal)
        .ThenBy(location => location.SourceSpan.Start)
        .FirstOrDefault();
}
