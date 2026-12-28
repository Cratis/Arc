// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.Reporting;

/// <summary>
/// Reports on the document of a <see cref="ScreenplayGenerationRun"/>.
/// </summary>
/// <param name="projects">The projects the run read.</param>
internal sealed class ScreenplayRunReporter(IReadOnlyList<DotNetProjectCompilation> projects)
{
    /// <summary>
    /// Reports on the document a run handed out.
    /// </summary>
    /// <param name="run">The run to report on.</param>
    /// <returns>The document and its report.</returns>
    public ScreenplayReportGenerationResult Report(ScreenplayGenerationRun run)
    {
        var generation = run.ToResult();
        var declarations = new SourceDeclarations(projects);
        var facts = new ScreenplayFacts(declarations);
        var (contribution, omissions) = facts.From(run.Analysis.Model);
        var result = new ScreenplayReportGenerationResult(generation) { OmittedDeclarations = omissions };
        var admission = AdapterContributionAdmission.Admit(
            ScreenplayFacts.Descriptor,
            new() { Adapter = ScreenplayFacts.Descriptor.Identity, Facts = contribution, Diagnostics = [] },
            declarations);
        if (admission.Snapshot is not { } snapshot)
        {
            return result with { AdmissionDiagnostics = admission.Diagnostics };
        }

        return result with
        {
            Report = new PrintedDocumentReporter().Report(new()
            {
                Source = run.IsRefused ? null : run.Source,
                Adapter = snapshot.Descriptor,
                Facts = [.. snapshot.Facts],
                Diagnostics = [.. ReportedDiagnostics.From(run)],
                Links = [.. new PrintedDeclarationLinks(facts).From(run, snapshot.Facts.Select(fact => fact.Id))]
            })
        };
    }
}
