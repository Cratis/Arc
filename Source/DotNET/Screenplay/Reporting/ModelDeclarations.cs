// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Projections;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Lists the declarations of the model a report has facts about.
/// </summary>
internal static class ModelDeclarations
{
    static readonly ScreenplayNaming _naming = new();

    /// <summary>
    /// Lists the artifacts of a whole model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The declarations.</returns>
    public static IEnumerable<ModelDeclaration> ArtifactsOf(ApplicationModel model) =>
        SharedArtifactsOf(model).Concat(model.Slices.SelectMany(ArtifactsOf));

    /// <summary>
    /// Lists the artifacts of a model that belong to no slice.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <returns>The declarations.</returns>
    public static IEnumerable<ModelDeclaration> SharedArtifactsOf(ApplicationModel model) =>
        model.Concepts.Select(_ => new ModelDeclaration(ArtifactKind.Concept, _.Name, _.DeclaredAt))
            .Concat(model.Types.Select(_ => new ModelDeclaration(ArtifactKind.CompositeType, _.Name, _.DeclaredAt)));

    /// <summary>
    /// Lists the artifacts of a slice.
    /// </summary>
    /// <param name="slice">The slice.</param>
    /// <returns>The declarations.</returns>
    public static IEnumerable<ModelDeclaration> ArtifactsOf(SliceModel slice) =>
        slice.Commands.Select(_ => new ModelDeclaration(ArtifactKind.Command, _.Name, _.DeclaredAt))
            .Concat(slice.Events.Select(_ => new ModelDeclaration(ArtifactKind.Event, _.Name, _.DeclaredAt)))
            .Concat(slice.Queries.Select(_ => new ModelDeclaration(ArtifactKind.Query, _.Name, _.DeclaredAt)))
            .Concat(slice.ReadModels.Select(_ => new ModelDeclaration(ArtifactKind.ReadModel, _.Name, _.DeclaredAt)))
            .Concat(slice.Projections.Select(_ => new ModelDeclaration(ArtifactKind.Projection, _.Identifier, _.DeclaredAt)))
            .Concat(slice.Publications.Select(PublicationOf));

    /// <summary>
    /// Gets a publication declaration using the same name as the projection printer.
    /// </summary>
    /// <param name="publication">The recovered publication.</param>
    /// <returns>The declaration.</returns>
    public static ModelDeclaration PublicationOf(ProjectionModel publication) => new(
        ArtifactKind.Projection,
        ProjectionSyntaxBuilder.GetName(publication, _naming.ToDeclarationName(publication.ReadModel), _naming),
        publication.DeclaredAt,
        IsPublication: true);
}
