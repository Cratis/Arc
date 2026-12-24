// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Events;
using Cratis.Arc.Screenplay.Analysis.Policies;
using Cratis.Arc.Screenplay.Analysis.Queries;
using Cratis.Arc.Screenplay.Analysis.ReadModels;
using Cratis.Arc.Screenplay.Analysis.Screens;
using Cratis.Arc.Screenplay.Analysis.Slices;
using Cratis.Arc.Screenplay.Analysis.Specifications;
using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis;

/// <summary>
/// Represents an <see cref="IApplicationModelAnalyzer"/> that recovers the model from the source of an application.
/// </summary>
/// <param name="userInterfaceFiles">The <see cref="IUserInterfaceFiles"/> the screens of a slice are found through.</param>
/// <remarks>
/// Projects are read in a fixed order, namespaces within a project are read in order and everything within a slice is
/// ordered explicitly, so the same source always yields the same model whichever order its projects were handed over
/// in - which is what makes the document it produces something worth committing.
/// </remarks>
public class ApplicationModelAnalyzer(IUserInterfaceFiles userInterfaceFiles) : IApplicationModelAnalyzer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicationModelAnalyzer"/> class reading the file system the
    /// source was built from.
    /// </summary>
    /// <remarks>
    /// A compilation answers for everything but the file realizing a screen, which is why that one question is
    /// asked of a collaborator. This is the single place the answer comes from a real disk, so a host that wants a
    /// compilation analyzed without one substitutes it and everything else stays as it is.
    /// </remarks>
    public ApplicationModelAnalyzer()
        : this(new UserInterfaceFiles())
    {
    }

    /// <inheritdoc/>
    public ApplicationModelAnalysis Analyze(Compilation compilation, ScreenplayOptions options) =>
        Analyze([compilation], options);

    /// <inheritdoc/>
    public ApplicationModelAnalysis Analyze(IReadOnlyList<Compilation> compilations, ScreenplayOptions options)
    {
        var ordered = AnalyzedCompilations.Ordered(compilations);
        var domain = options.Domain ?? AnalyzedCompilations.NameOf(ordered) ?? ScreenplayOptions.DefaultName;
        var whole = new WholeApplication(ordered, new ScreenplayDiagnostics())
        {
            Files = userInterfaceFiles,
            AuthoringOnlyConstructs = options.AuthoringOnlyConstructs,
            MaximumExecutableModelVersion = options.MaximumExecutableModelVersion,
            ExecutableRoutes = options.MaximumExecutableModelVersion is not { } cap || cap.IsAtLeast(SemanticVersion.V8)
        };
        whole.Models.MarkedScenarioValues = options.MarkedScenarioValues;
        var diagnostics = whole.Diagnostics;

        var catalogs = ordered.Select(ArtifactCatalog.From).ToList();
        var paths = SourceRoots.Across(ordered, catalogs, diagnostics, domain);
        var projects = ordered
            .Select((compilation, index) => CompilationAnalysis.Of(compilation, catalogs[index], paths[index], whole))
            .ToList();

        whole.AggregateRoots.Report(diagnostics);
        var retained = SliceUnion.OneBuilderPerReadModel(PublicationSliceAdmission.Apply(CaptureSliceAdmission.Apply(SliceUnion.Of(projects.SelectMany(_ => _.Slices), diagnostics), projects), projects), diagnostics);
        whole.Elsewhere.ReadRoutes(userInterfaceFiles, ordered.Select((compilation, index) => SourcePaths.RootOf(compilation, catalogs[index])), retained, diagnostics);
        var joined = whole.Elsewhere.Apply(retained);
        var placedSlices = ReadModelPlacement.Place(
            Specified(projects, joined, diagnostics, (new HeldValues(whole.Models), SpecificationQueryCatalog.From(catalogs))),
            whole.ReadModels,
            whole.Types,
            new ScreenplayNaming(),
            diagnostics);
        var slices = placedSlices.ToList();
        var graphCatalog = new Graphs.GraphCatalog(whole.Types, new EventReader(new PropertyReader(whole.Types), diagnostics), diagnostics);
        var graphs = graphCatalog.Read(catalogs.SelectMany(catalog => catalog.Types), slices);
        var imports = ExternalEvents.Resolve(ordered, slices, diagnostics).Concat(graphCatalog.Imports).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        NamespacesWithoutStructure.Report(slices, diagnostics, options.SegmentsToSkip ?? 0);

        // How serious source that did not compile is depends on how much survived it, so it is reported once the
        // slices are in rather than on the way in. Source that did not compile still suppresses "declares nothing" -
        // an empty document from a broken build is the broken build, not an application with nothing in it - and
        // when it is reported as a warning the suppression can never apply, because a warning is only ever reached
        // when something was recovered and something recovered is a slice. Each project answers for its own source,
        // so a build broken in one of them says nothing about the ones that built.
        var failedToCompile = false;
        foreach (var project in projects)
        {
            failedToCompile |= project.ReportCompilationErrors(diagnostics);
        }

        var declaredSources = Commands.StageEventSourceDeclarations.Read(whole, catalogs, options);
        var readMode = ProtectedReads.DeclaredMode(ordered);
        var availability = AvailabilityDeclarations.In(ordered, catalogs, diagnostics);
        var model = new ApplicationModel(
            domain,
            options.Module ?? options.Domain ?? ScreenplayOptions.DefaultName,
            whole.Types.Concepts,
            new PolicyCatalog(ordered, domain, diagnostics).Declare(slices.SelectMany(AuthorizationsIn)),
            slices,
            whole.Types.Types)
        {
            DeclaredCommandReadMode = readMode,
            Graphs = graphs,
            DeclaredEventSources = declaredSources,
            Imports = imports,
            ContextValues = [.. ContextValueRegistrations.In(ordered, diagnostics), .. availability.Provided],
            Audiences = availability.Audiences,
            Availabilities = availability.Blocks,
            ScopeGates = availability.ScopeGates,
            EventProducerCounts = EventProducers.Across(ordered, slices, whole.Models)
        };

        whole.Types.RegisterDeclarations(
            catalogs.Where((_, index) => options.IncludesDeclarationsFrom(ordered[index])).SelectMany(catalog => catalog.Types),
            model,
            options);
        foreach (var project in projects)
        {
            project.LinkConceptValidations();
        }

        // Complete both declaration and validation discovery before reporting or materializing their contracts.
        TypesTheDocumentCannotName.Report(whole.Types, diagnostics, domain);
        model = model with { Concepts = whole.Types.Concepts, Types = whole.Types.Types };

        // Decided once declarations are registered: a project that only declares a concept still emits that concept.
        if (slices.Count == 0 && declaredSources.Length == 0 && !failedToCompile && readMode is null && !model.Concepts.Any())
        {
            diagnostics.Information(
                ScreenplayDiagnosticCodes.AnalysisUnavailable,
                "The source declares nothing that can be expressed, so the generated document describes nothing",
                domain);
        }

        return new(UuidComparisonVersionAdmission.Apply(DateComparisonVersionAdmission.Apply(model, options.MaximumExecutableModelVersion, diagnostics), options.MaximumExecutableModelVersion, diagnostics), diagnostics.All);
    }

    /// <summary>
    /// Puts every scenario the application specifies its slices by under the slice it belongs to.
    /// </summary>
    /// <param name="projects">The projects the application is written as, in the order they were read.</param>
    /// <param name="slices">The slices of the application, joined across every project.</param>
    /// <param name="diagnostics">The diagnostics to report to.</param>
    /// <param name="reading">The held values cached for the analysis, and the queries the application declares.</param>
    /// <returns>The slices, each carrying the scenarios it is specified by.</returns>
    /// <remarks>
    /// A scenario is written in one project and reads the symbols of that project's compilation, so it is recovered
    /// per project exactly as an artifact is. Which slice it belongs to is a different question: a scenario names no
    /// slice, it is placed by the namespace above it that declares one, and nothing says the project declaring that
    /// slice is the project the scenario was written in - a bounded context handling its commands beside the contracts
    /// project publishing its events is specified from the project holding the handlers. So placement is decided
    /// against the slices of the whole application rather than the slices of the project the scenario came from, which
    /// is why this reads them once the union is in rather than within each project.
    /// </remarks>
    static IReadOnlyList<SliceModel> Specified(
        IReadOnlyList<CompilationAnalysis> projects,
        IReadOnlyList<SliceModel> slices,
        ScreenplayDiagnostics diagnostics,
        (HeldValues HeldValues, IReadOnlyList<SpecificationQueryCatalog.Entry> Queries) reading)
    {
        var namespaces = slices.Select(_ => _.Namespace).ToList();
        var catalogs = projects.Select(_ => _.Specifications(namespaces, diagnostics, reading.HeldValues, reading.Queries)).ToList();

        return
        [
            .. slices.Select(slice => slice with
            {
                Specifications = SliceUnion.Specifications(
                    catalogs.SelectMany(_ => _.For(slice.Namespace)),
                    slice.Namespace,
                    diagnostics)
            })
        ];
    }

    /// <summary>
    /// Gets everything within a slice that requires something of the caller.
    /// </summary>
    /// <param name="slice">The slice to read.</param>
    /// <returns>The authorizations.</returns>
    static IEnumerable<AuthorizationModel> AuthorizationsIn(SliceModel slice) =>
        slice.Commands.Select(_ => _.Authorization).Concat(slice.Queries.Select(_ => _.Authorization)).OfType<AuthorizationModel>();
}
