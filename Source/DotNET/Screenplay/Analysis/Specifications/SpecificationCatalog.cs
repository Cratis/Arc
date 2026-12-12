// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Queries;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Holds every scenario the application specifies its slices by, arranged under the slice each belongs to.
/// </summary>
/// <remarks>
/// Specifications are read once the slices are in, because which slice a scenario belongs to is answered by which
/// namespaces turned out to declare one. Reading them alongside would mean deciding that against namespaces still
/// being read, and a scenario would land under a different slice depending on the order the compilation was walked.
/// </remarks>
public class SpecificationCatalog
{
    readonly Dictionary<string, List<SpecificationModel>> _bySlice;

    SpecificationCatalog(Dictionary<string, List<SpecificationModel>> bySlice) => _bySlice = bySlice;

    /// <summary>
    /// Reads every specification the compilation declares.
    /// </summary>
    /// <param name="models">The <see cref="SemanticModels"/> every body is read through.</param>
    /// <param name="catalog">The catalogue of everything the compilation declares.</param>
    /// <param name="slices">The namespaces a slice was recovered from.</param>
    /// <param name="diagnostics">The <see cref="ScreenplayDiagnostics"/> anything unreadable is reported to.</param>
    /// <param name="heldValues">The held values cached for the analysis.</param>
    /// <returns>The <see cref="SpecificationCatalog"/>.</returns>
    /// <remarks>
    /// Which scenarios are read is decided by the catalogue of one project, because a scenario is declared where it is
    /// written. What each of them states is read through the models of the whole application, because the values it
    /// states are routinely declared somewhere else entirely.
    /// </remarks>
    public static SpecificationCatalog Read(
        SemanticModels models,
        ArtifactCatalog catalog,
        IEnumerable<string> slices,
        ScreenplayDiagnostics diagnostics,
        HeldValues? heldValues = null) =>
        Read(models, catalog, slices, diagnostics, heldValues, []);

    /// <summary>
    /// Gets the specifications belonging to a slice.
    /// </summary>
    /// <param name="namespace">The namespace of the slice.</param>
    /// <returns>The specifications, ordered by name.</returns>
    public IEnumerable<SpecificationModel> For(string @namespace) =>
        _bySlice.TryGetValue(@namespace, out var specifications)
            ? specifications.OrderBy(_ => _.Name, StringComparer.Ordinal)
            : [];

    /// <summary>
    /// Reads every specification the compilation declares, matching query scenarios against the declared queries.
    /// </summary>
    /// <param name="models">The <see cref="SemanticModels"/> every body is read through.</param>
    /// <param name="catalog">The catalogue of everything the compilation declares.</param>
    /// <param name="slices">The namespaces a slice was recovered from.</param>
    /// <param name="diagnostics">The <see cref="ScreenplayDiagnostics"/> anything unreadable is reported to.</param>
    /// <param name="heldValues">The held values cached for the analysis.</param>
    /// <param name="queries">The queries the application declares, which a query scenario's call is matched against.</param>
    /// <returns>The <see cref="SpecificationCatalog"/>.</returns>
    internal static SpecificationCatalog Read(
        SemanticModels models,
        ArtifactCatalog catalog,
        IEnumerable<string> slices,
        ScreenplayDiagnostics diagnostics,
        HeldValues? heldValues,
        IReadOnlyList<SpecificationQueryCatalog.Entry> queries)
    {
        var reader = new SpecificationReader(models, diagnostics, heldValues);
        var reactors = new ReactorSpecificationReader(models, diagnostics, heldValues);
        var queryScenarios = new SpecificationQueryBridge(models, queries, diagnostics);
        var theories = new SpecificationTheories(models, diagnostics);
        var placement = new SpecificationPlacement(slices);
        var bySlice = new Dictionary<string, List<SpecificationModel>>(StringComparer.Ordinal);
        var renderedPublications = RenderedPublicationSpecification.Read(catalog.Types, placement, models, diagnostics);
        var remaining = catalog.Types.Where(type => !renderedPublications.ContainsKey(type)).ToArray();
        var literalRows = new SpecificationLiteralRows(models, diagnostics, heldValues).Read(remaining, placement);
        var renderedRemovals = RenderedReadModelAbsence.Read(remaining, placement, models, reader, diagnostics);

        foreach (var (type, publication) in renderedPublications)
        {
            if (publication is not null && placement.SliceOf(type) is { } publicationSlice)
            {
                Add(bySlice, publicationSlice, publication);
            }
        }

        foreach (var type in remaining.Where(type => !theories.Report(type, reader.IsSpecification(type))))
        {
            if (renderedRemovals.TryGetValue(type, out var removal))
            {
                if (removal is not null && placement.SliceOf(type) is { } renderedSlice)
                {
                    Add(bySlice, renderedSlice, removal);
                }

                continue;
            }

            if (!reader.IsSpecification(type))
            {
                ReadOtherScenario(type, (reader, reactors, queryScenarios), (placement, bySlice, diagnostics));
                continue;
            }

            if (placement.SliceOf(type) is not { } slice)
            {
                diagnostics.Warning(
                    ScreenplayDiagnosticCodes.UnreadableSpecification,
                    $"The scenario '{type.Name}' was left out because no namespace above it declares a slice for it to specify",
                    type.ToDisplayString());

                continue;
            }

            var reading = literalRows.TryGetValue(type, out var row) ? row : reader.Read(type, SpecificationPlacement.NameOf(type, slice));
            if (reading is { } specification)
            {
                Add(bySlice, slice, specification);
            }
        }

        return new(bySlice);
    }

    /// <summary>
    /// Reports a scenario a slice is specified by that the language has nowhere to put.
    /// </summary>
    /// <param name="scenario">The name of the scenario, or <see langword="null"/> when there is nothing to report.</param>
    /// <param name="type">The type declaring the specification.</param>
    /// <param name="diagnostics">The diagnostics to report to.</param>
    /// <remarks>
    /// This is said before the specification is placed under a slice rather than after, because where it belongs is
    /// beside the point: nothing of it is going into the document either way, and a scenario nobody hears about is
    /// exactly as lost whichever namespace it sits in.
    /// </remarks>
    static void Report(string? scenario, INamedTypeSymbol type, ScreenplayDiagnostics diagnostics)
    {
        if (scenario is null)
        {
            return;
        }

        diagnostics.Warning(
            ScreenplayDiagnosticCodes.ScenarioWithoutCounterpart,
            $"The scenario '{type.Name}' is written as a {scenario}, which specifies the slice through something the language has nowhere to hold, so the whole of it was left out",
            type.ToDisplayString());
    }

    /// <summary>
    /// Reads a scenario that is not a specification: a reactor scenario, or one written in a form with no counterpart.
    /// </summary>
    /// <param name="type">The type declaring the scenario.</param>
    /// <param name="readers">The readers of specifications, of reactor scenarios and of query scenarios.</param>
    /// <param name="target">Where the scenario is placed and reported.</param>
    static void ReadOtherScenario(
        INamedTypeSymbol type,
        (SpecificationReader Specifications, ReactorSpecificationReader Reactors, SpecificationQueryBridge Queries) readers,
        (SpecificationPlacement Placement, Dictionary<string, List<SpecificationModel>> BySlice, ScreenplayDiagnostics Diagnostics) target)
    {
        if (ReactorSpecificationReader.ReactorOf(type) is { } reactor)
        {
            ReadReactorScenario(type, reactor, readers.Reactors, target.Placement, target.BySlice, target.Diagnostics);
            return;
        }

        if (readers.Queries.TryRead(type, target.Placement, out var read))
        {
            if (read is { } recovered)
            {
                Add(target.BySlice, recovered.Slice, recovered.Specification);
            }

            return;
        }

        Report(readers.Specifications.ScenarioWithoutCounterpart(type), type, target.Diagnostics);
    }

    /// <summary>
    /// Reads a reactor scenario, reporting it when it has no counterpart.
    /// </summary>
    /// <param name="type">The type declaring the scenario.</param>
    /// <param name="reactor">The reactor it is a scenario of.</param>
    /// <param name="reader">The reader of reactor scenarios.</param>
    /// <param name="placement">The placement of scenarios under slices.</param>
    /// <param name="bySlice">The specifications collected so far.</param>
    /// <param name="diagnostics">The diagnostics to report to.</param>
    static void ReadReactorScenario(
        INamedTypeSymbol type,
        INamedTypeSymbol reactor,
        ReactorSpecificationReader reader,
        SpecificationPlacement placement,
        Dictionary<string, List<SpecificationModel>> bySlice,
        ScreenplayDiagnostics diagnostics)
    {
        if (reader.WithoutCounterpart(type, reactor) is { } reason)
        {
            diagnostics.Warning(
                ScreenplayDiagnosticCodes.ScenarioWithoutCounterpart,
                $"The scenario '{type.Name}' is written as a ReactorScenario {reason}, which the language has nowhere to hold, so the whole of it was left out",
                type.ToDisplayString());

            return;
        }

        if (placement.SliceOf(type) is not { } slice)
        {
            diagnostics.Warning(
                ScreenplayDiagnosticCodes.UnreadableSpecification,
                $"The scenario '{type.Name}' was left out because no namespace above it declares a slice for it to specify",
                type.ToDisplayString());

            return;
        }

        if (reader.Read(type, reactor, SpecificationPlacement.NameOf(type, slice)) is { } specification)
        {
            Add(bySlice, slice, specification);
        }
    }

    /// <summary>
    /// Adds a specification under the slice it belongs to.
    /// </summary>
    /// <param name="bySlice">The specifications collected so far.</param>
    /// <param name="slice">The namespace of the slice.</param>
    /// <param name="specification">The specification to add.</param>
    static void Add(Dictionary<string, List<SpecificationModel>> bySlice, string slice, SpecificationModel specification)
    {
        if (!bySlice.TryGetValue(slice, out var specifications))
        {
            specifications = [];
            bySlice[slice] = specifications;
        }

        specifications.Add(specification);
    }
}
