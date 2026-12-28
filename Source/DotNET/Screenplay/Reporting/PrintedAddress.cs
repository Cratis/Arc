// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Syntax;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Represents where a printed document declares something.
/// </summary>
/// <param name="Kind">The kind of declaration, as a report writes it.</param>
/// <param name="Container">The dotted path of the module, features and slice holding it, empty at the top of the document.</param>
/// <param name="Name">The printed name.</param>
/// <remarks>
/// A printed name never holds a dot, so the dotted path tells containers apart.
/// </remarks>
internal sealed record PrintedAddress(string Kind, string Container, string Name)
{
    const string SpecificationKind = "specification";

    /// <summary>
    /// Gets the address of an artifact.
    /// </summary>
    /// <param name="kind">The kind of artifact.</param>
    /// <param name="container">The names of its containers, outermost first.</param>
    /// <param name="name">The printed name.</param>
    /// <returns>The address.</returns>
    public static PrintedAddress Of(ArtifactKind kind, string[] container, string name) => new(KindOf(kind), string.Join('.', container), name);

    /// <summary>
    /// Gets the address of a specification.
    /// </summary>
    /// <param name="container">The names of its containers, outermost first.</param>
    /// <param name="name">The printed name.</param>
    /// <returns>The address.</returns>
    public static PrintedAddress OfSpecification(string[] container, string name) => new(SpecificationKind, string.Join('.', container), name);

    /// <summary>
    /// Lists the addresses a document declares.
    /// </summary>
    /// <param name="application">The document.</param>
    /// <returns>One address per declaration.</returns>
    public static IEnumerable<PrintedAddress> In(ApplicationSyntax application) =>
        application.Concepts.Select(_ => Of(ArtifactKind.Concept, [], _.Name))
            .Concat((application.Types ?? []).Select(_ => Of(ArtifactKind.CompositeType, [], _.Name)))
            .Concat(application.Modules.SelectMany(module => module.Features.SelectMany(feature => In(feature, [module.Name]))));

    /// <summary>
    /// Gets the report's declaration kind for an artifact.
    /// </summary>
    /// <param name="kind">The artifact kind.</param>
    /// <returns>The declaration kind.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The report has no declaration of this kind.</exception>
    public static string KindOf(ArtifactKind kind) => kind switch
    {
        ArtifactKind.Command => "command",
        ArtifactKind.Event => "event",
        ArtifactKind.Query => "query",
        ArtifactKind.ReadModel => "readModel",
        ArtifactKind.Projection => "projection",
        ArtifactKind.Concept => "concept",
        ArtifactKind.CompositeType => "type",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A report has no declaration of this kind")
    };

    /// <summary>
    /// Links a fact to the address.
    /// </summary>
    /// <param name="fact">The identity of the fact.</param>
    /// <returns>The link.</returns>
    public PrintedDeclarationLink LinkTo(FactId fact) => new()
    {
        Fact = fact,
        Kind = Kind,
        Path = [.. Container.Split('.', StringSplitOptions.RemoveEmptyEntries)],
        Name = Name
    };

    static IEnumerable<PrintedAddress> In(FeatureSyntax feature, string[] parent)
    {
        string[] path = [.. parent, feature.Name];

        return feature.Features.SelectMany(child => In(child, path))
            .Concat(feature.Slices.SelectMany(slice => In(slice, [.. path, slice.Name])));
    }

    static IEnumerable<PrintedAddress> In(SliceSyntax slice, string[] container) =>
        slice.Commands.Select(_ => Of(ArtifactKind.Command, container, _.Name))
            .Concat(slice.Events.Select(_ => Of(ArtifactKind.Event, container, _.Name)))
            .Concat(slice.Queries.Select(_ => Of(ArtifactKind.Query, container, _.Name)))
            .Concat((slice.ReadModels ?? []).Select(_ => Of(ArtifactKind.ReadModel, container, _.Name)))
            .Concat(slice.Projections.Select(_ => Of(ArtifactKind.Projection, container, _.Name)))
            .Concat(slice.Specifications.Where(_ => !_.Cases.Any()).Select(_ => OfSpecification(container, _.Name)));
}
