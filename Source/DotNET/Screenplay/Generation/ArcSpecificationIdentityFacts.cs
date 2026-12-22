// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Types;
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
    static readonly string[] _protectionMarkings =
    [
        WellKnownTypeNames.PiiAttribute,
        WellKnownTypeNames.EncryptedAttribute,
        WellKnownTypeNames.NotAuditedAttribute
    ];

    HashSet<SubjectId>? _memberMarkedConcepts;

    /// <summary>
    /// Reads the command's identifier, its productions for the stated events, and their concept declarations.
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
        var identifier = new CommandIdentifierReader(models, new ScreenplayDiagnostics()).Read(command, command.Name);
        if (identifier is null ||
            command.DeclaredProperties().SingleOrDefault(property => property.Name == identifier) is not { } property ||
            AuthoredLocation(property) is not { } source)
        {
            yield break;
        }

        yield return new ArtifactMemberRoleFact
        {
            Id = FactId("identifier", commandKey.Subject, property.Name),
            Subject = commandKey.Subject,
            Evidence = evidence.For(source, "The command declares this exact event source identifier"),
            Definition = new()
            {
                Member = new() { Artifact = commandKey, Name = property.Name },
                Role = ArtifactMemberRoleKind.EventSourceIdentifier
            }
        };

        foreach (var (eventKey, eventType) in events)
        {
            if (ProductionSource(command, eventType) is { } handler)
            {
                yield return new RelationshipFact
                {
                    Id = FactId("produces", commandKey.Subject, eventKey.Subject.Value),
                    Subject = commandKey.Subject,
                    Evidence = evidence.For(handler, "The command handler signature names this event without overriding its event source"),
                    Definition = new()
                    {
                        Key = new() { Kind = RelationshipKind.Produces, Source = commandKey.Subject, Target = eventKey.Subject }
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

    static bool KeepsCommandContext(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => KeepsCommandContext(array.ElementType),
        INamedTypeSymbol { IsTupleType: true } tuple =>
            tuple.TupleElements.All(element => EventReader.IsEvent(element.Type)) || EventResponseTuples.UsesCommandContext(tuple),
        INamedTypeSymbol named => named.TypeArguments.All(KeepsCommandContext),
        _ => true
    };

    static bool IsProtectedType(INamedTypeSymbol wrapper)
    {
        for (INamedTypeSymbol? type = wrapper; type is not null; type = type.BaseType)
        {
            if (_protectionMarkings.Any(marking => type.HasAttribute(marking)))
            {
                return true;
            }
        }

        return false;
    }

    static IEnumerable<INamedTypeSymbol> SourceTypes(INamespaceOrTypeSymbol scope)
    {
        if (scope is INamedTypeSymbol { DeclaringSyntaxReferences.Length: > 0 } type)
        {
            yield return type;
        }

        var children = scope is INamespaceSymbol space
            ? space.GetNamespaceMembers().Concat<INamespaceOrTypeSymbol>(space.GetTypeMembers())
            : scope.GetTypeMembers();
        foreach (var nested in children.SelectMany(SourceTypes))
        {
            yield return nested;
        }
    }

    static IEnumerable<INamedTypeSymbol> CarriedTypes(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => CarriedTypes(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.SelectMany(CarriedTypes).Prepend(named),
        _ => []
    };

    Location? ProductionSource(INamedTypeSymbol command, INamedTypeSymbol eventType)
    {
        var handlers = command.GetMembers(CommandReader.HandleMethod).OfType<IMethodSymbol>()
            .Where(method => method is { MethodKind: MethodKind.Ordinary, IsStatic: false } &&
                HandlerBodies.EventTypesIn(method.ReturnType).Any(produced => DeclaredTypeIdentity.IsSame(produced, eventType)))
            .ToArray();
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
            IsProtectedConcept(wrapper, subject))
        {
            return [];
        }

        return DotNetConceptFacts.Emit(wrapper, backing, subject, evidence.For(source, "The source concept declares this backing type"));
    }

    bool IsProtectedConcept(INamedTypeSymbol wrapper, SubjectId subject) => IsProtectedType(wrapper) ||
        (_memberMarkedConcepts ??= ReadMemberMarkedConcepts()).Contains(subject);

    HashSet<SubjectId> ReadMemberMarkedConcepts() => context.Projects
        .SelectMany(project => SourceTypes(project.Compilation.Assembly.GlobalNamespace))
        .SelectMany(type => type.GetMembers().OfType<IPropertySymbol>().Concat(type.DeclaredProperties()))
        .Where(property => _protectionMarkings.Any(marking => MemberAttributes.Has(property, marking)))
        .SelectMany(property => CarriedTypes(property.Type).Concat(CarriedTypes(UnderlyingTypes.Of(property.Type))))
        .Where(type => !type.IsGenericType && type.FindBase(WellKnownTypeNames.ConceptAs) is not null)
        .Select(models.SourceOf)
        .Select(context.SubjectForType).OfType<SubjectId>()
        .ToHashSet();

    Location? AuthoredLocation(ISymbol symbol) => FirstLocation(symbol.Locations);

    Location? FirstLocation(IEnumerable<Location> locations) => locations
        .Where(location => location.SourceTree is { } tree && context.Projects.Any(project => project.AuthoredSyntaxTrees.Contains(tree)))
        .OrderBy(location => location.SourceTree!.FilePath, StringComparer.Ordinal)
        .ThenBy(location => location.SourceSpan.Start)
        .FirstOrDefault();
}
