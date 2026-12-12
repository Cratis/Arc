// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.Analysis.Slices;

/// <summary>
/// Keeps a publication in code when its slice is not purely an outbound translation of it.
/// </summary>
internal static class PublicationSliceAdmission
{
    /// <summary>
    /// Keeps the publications of the slices that are purely an outbound translation, and the reactors of the others.
    /// </summary>
    /// <param name="slices">The joined slices.</param>
    /// <param name="projects">The projects the slices were read from.</param>
    /// <returns>The slices, with the publications the translation does not hold given back to code.</returns>
    internal static IReadOnlyList<SliceModel> Apply(IReadOnlyList<SliceModel> slices, IReadOnlyList<CompilationAnalysis> projects) =>
        [.. slices.Select(slice => ApplyTo(slice, projects))];

    static bool HasOtherBehavior(SliceModel slice) =>
        slice.Commands.Any() || slice.Queries.Any() || slice.Projections.Any() || slice.Reactors.Any() || slice.Constraints.Any() || slice.Captures.Any();

    static bool DeclaresEveryTarget(SliceModel slice) =>
        slice.Publications.All(publication => slice.Events.Any(@event => string.Equals(@event.Name, publication.ReadModel, StringComparison.Ordinal) && string.IsNullOrEmpty(@event.Origin)));

    static SliceModel ApplyTo(SliceModel slice, IReadOnlyList<CompilationAnalysis> projects)
    {
        if (!slice.Publications.Any() || (!HasOtherBehavior(slice) && DeclaresEveryTarget(slice)))
        {
            return slice;
        }

        // Outbound translation applies to every output of the slice, and a public event is only declared by the slice that
        // publishes it. Retain all publication code instead of emitting a partial slice.
        return slice with
        {
            Kind = slice.Captures.Any() ? slice.Kind : SliceKind.Automation,
            Publications = [],
            Reactors = [.. slice.Reactors.Concat(projects.SelectMany(project => project.PublishedReactors(slice))).DistinctBy(reactor => reactor.Name)]
        };
    }
}
