// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Turns the declarations of an <see cref="ApplicationModel"/> into generation facts.
/// </summary>
/// <param name="declarations">The <see cref="SourceDeclarations"/> resolving where each was declared.</param>
internal sealed class ScreenplayFacts(SourceDeclarations declarations)
{
    /// <summary>
    /// The descriptor of the adapter contributing the facts.
    /// </summary>
    public static readonly AdapterDescriptor Descriptor = new()
    {
        Identity = new() { Id = "cratis.arc.screenplay", Version = "1.0.0" },
        SourceLanguage = AdapterSourceLanguage.CSharp,
        Category = AdapterCategory.ApplicationFramework,
        RequiredHostCapabilities = [AdapterHostCapability.AuthoredSource],
        EmittedFactCapabilities = [GenerationFactCapability.Artifact, GenerationFactCapability.SpecificationScenario]
    };

    /// <summary>
    /// Reads the facts of a model.
    /// </summary>
    /// <param name="model">The model holding everything recovered from the source.</param>
    /// <returns>The facts ordered by identity, and the declarations that did not contribute facts.</returns>
    public (IReadOnlyList<GenerationFact> Facts, IReadOnlyList<ScreenplayReportOmission> Omissions) From(ApplicationModel model)
    {
        var artifacts = ModelDeclarations.ArtifactsOf(model).ToArray();
        var recovered = artifacts.Select(RecoverArtifact)
            .Concat(model.Slices.SelectMany(slice => slice.Specifications.Select(specification => RecoverScenario(specification, slice, artifacts))))
            .ToArray();

        return (
            recovered.Select(entry => entry.Fact).OfType<GenerationFact>()
                .DistinctBy(fact => fact.Id).OrderBy(fact => fact.Id.Value, StringComparer.Ordinal).ToArray(),
            recovered.Select(entry => entry.Omission).OfType<ScreenplayReportOmission>().ToArray());
    }

    /// <summary>
    /// Gets the identity of the fact about an artifact.
    /// </summary>
    /// <param name="kind">The kind of the artifact.</param>
    /// <param name="origin">Where it was declared.</param>
    /// <param name="isPublication">Whether it is a publication, which can share a declaring type with an ordinary projection.</param>
    /// <returns>The identity, or <see langword="null"/> when its declaration cannot be resolved.</returns>
    public FactId? ArtifactId(ArtifactKind kind, SourceOrigin origin, bool isPublication = false) =>
        declarations.SubjectOf(origin) is { } subject ? ArtifactId(kind, subject, isPublication) : null;

    /// <summary>
    /// Gets the identity of the fact about a specification.
    /// </summary>
    /// <param name="specification">The specification.</param>
    /// <returns>The identity, or <see langword="null"/> when its declaration cannot be resolved.</returns>
    public FactId? ScenarioId(SpecificationModel specification) =>
        declarations.SubjectOf(specification.DeclaredAt) is { } subject ? ScenarioId(subject) : null;

    static FactId ArtifactId(ArtifactKind kind, SubjectId subject, bool isPublication) =>
        IdOf(isPublication ? "Projection:publication" : kind.ToString(), subject);

    static FactId ScenarioId(SubjectId subject) => IdOf("Specification", subject);

    static FactId IdOf(string kind, SubjectId subject) => new() { Value = $"{Descriptor.Identity.Id}:{kind}:{subject.Value}" };

    static Evidence EvidenceOf(SourceRange? range) => new()
    {
        Adapter = Descriptor.Identity,
        Strength = EvidenceStrength.Exact,
        Source = range
    };

    /// <summary>
    /// Finds the publications declared at an origin.
    /// </summary>
    /// <param name="origin">Where the publication was declared.</param>
    /// <param name="artifacts">Every artifact of the model.</param>
    /// <returns>The matching projections, which can include an ordinary projection on the same source type because it has the same artifact key.</returns>
    static IEnumerable<ModelDeclaration> PublicationCandidates(SourceOrigin origin, IEnumerable<ModelDeclaration> artifacts) =>
        origin.Tree is null ? [] : artifacts.Where(artifact => artifact.Kind == ArtifactKind.Projection && IsAt(artifact.DeclaredAt, origin));

    static bool IsAt(SourceOrigin candidate, SourceOrigin target) =>
        candidate.Tree == target.Tree && candidate.Span == target.Span && candidate.Identity == target.Identity;

    (GenerationFact? Fact, ScreenplayReportOmission? Omission) RecoverArtifact(ModelDeclaration declaration) =>
        declarations.SubjectOf(declaration.DeclaredAt) is { } subject
            ? (Artifact(declaration, subject), null)
            : (null, new(PrintedAddress.KindOf(declaration.Kind), declaration.Name, ScreenplayReportOmissionReason.UnresolvedSubject));

    ArtifactFact Artifact(ModelDeclaration declaration, SubjectId subject)
    {
        var range = declarations.RangeOf(declaration.DeclaredAt);

        return new()
        {
            Id = ArtifactId(declaration.Kind, subject, declaration.IsPublication),
            Subject = subject,
            Evidence = EvidenceOf(range),
            Definition = new() { Key = new() { Subject = subject, Kind = declaration.Kind }, Name = declaration.Name, File = range?.Path }
        };
    }

    (GenerationFact? Fact, ScreenplayReportOmission? Omission) RecoverScenario(
        SpecificationModel specification,
        SliceModel slice,
        IEnumerable<ModelDeclaration> artifacts)
    {
        if (declarations.SubjectOf(specification.DeclaredAt) is not { } subject)
        {
            return (null, new("specification", specification.Name, ScreenplayReportOmissionReason.UnresolvedSubject));
        }

        if (TargetOf(specification, slice, artifacts) is not { } target)
        {
            return (null, new("specification", specification.Name, ScreenplayReportOmissionReason.NoCertainTarget));
        }

        return (new SpecificationScenarioFact
        {
            Id = ScenarioId(subject),
            Subject = subject,
            Evidence = EvidenceOf(declarations.RangeOf(specification.DeclaredAt)),
            Definition = new() { Key = new() { Scenario = subject }, Name = specification.Name, TargetArtifact = target }
        }, null);
    }

    /// <summary>
    /// Finds the one artifact a specification is about.
    /// </summary>
    /// <param name="specification">The specification.</param>
    /// <param name="slice">The slice it belongs to.</param>
    /// <param name="artifacts">Every artifact of the model.</param>
    /// <returns>The key of the artifact, or <see langword="null"/> when no single one is certain.</returns>
    ArtifactKey? TargetOf(SpecificationModel specification, SliceModel slice, IEnumerable<ModelDeclaration> artifacts) =>
        CandidatesFor(specification, slice, artifacts).Take(2).ToArray() is [var candidate] &&
        (specification.Publication is null || candidate.IsPublication) &&
        declarations.SubjectOf(candidate.DeclaredAt) is { } subject
            ? new() { Subject = subject, Kind = candidate.Kind }
            : null;

    IEnumerable<ModelDeclaration> CandidatesFor(SpecificationModel specification, SliceModel slice, IEnumerable<ModelDeclaration> artifacts) =>
        specification switch
        {
            { Read: { } read } => slice.Queries.Where(query => query.Name == read.Query)
                .Select(query => new ModelDeclaration(ArtifactKind.Query, query.Name, query.DeclaredAt)),
            { Reactor: not null } => [],
            { Publication: not null } => PublicationCandidates(specification.PublicationTarget, artifacts),
            _ => TypedCandidates(specification.DeclaredAt, artifacts)
        };

    IEnumerable<ModelDeclaration> TypedCandidates(SourceOrigin origin, IEnumerable<ModelDeclaration> artifacts) =>
        declarations.TargetOf(origin) is { } target
            ? artifacts.Where(artifact => artifact.Kind == target.Kind && declarations.Matches(artifact.DeclaredAt, target.Identity, target.Assembly))
            : [];
}
