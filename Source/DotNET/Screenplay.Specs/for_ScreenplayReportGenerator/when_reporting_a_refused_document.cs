// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_reporting_a_refused_document : Specification
{
    ScreenplayReportGenerationResult _result;

    void Because()
    {
        var project = ReportProjects.For(Analyzed.Compile(AnonymousPolicySources.Shared()));
        _result = new ScreenplayReportGenerator().Generate([project], new());
    }

    [Fact]
    void should_explain_the_refusal_without_claiming_a_document_was_printed()
    {
        _result.Generation.Source.ShouldBeEmpty();
        var report = _result.Report!.Report!;
        report.Observations.Select(observation => observation.Code).ShouldContain(AnonymousPolicySources.Unrepresentable);
        report.Facts.ShouldNotBeEmpty();
        report.Meaning.ShouldBeEmpty();
        report.Fingerprints.GeneratedSource.ShouldBeNull();
        report.Fingerprints.Semantic.ShouldBeNull();
    }
}
