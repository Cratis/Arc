// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Screenplay.Generation;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_admission_refuses_the_facts : Specification
{
    ScreenplayReportGenerationResult _result;

    void Because()
    {
        var compilation = Analyzed.Compile((Analyzed.SlicePath, LibrarySource.AuthorRegistration)).WithAssemblyName("..");
        var project = ReportProjects.For(compilation) with { Name = "Library" };
        _result = new ScreenplayReportGenerator().Generate([project], new() { Domain = "Library" });
    }

    [Fact]
    void should_return_admission_diagnostics_instead_of_a_report()
    {
        _result.Report.ShouldBeNull();
        _result.AdmissionDiagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(AdapterContributionAdmissionDiagnosticCode.InvalidSubject);
    }
}
