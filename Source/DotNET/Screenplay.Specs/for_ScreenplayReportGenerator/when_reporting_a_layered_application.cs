// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;
using Cratis.Arc.Screenplay.for_ScreenplayReportGenerator.given;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_reporting_a_layered_application : Specification
{
    readonly ScreenplayOptions _options = new() { Domain = "LibraryTrial", Module = "Library" };
    DotNetProjectCompilation[] _projects;
    ScreenplayGenerationResult _ordinary;
    ScreenplayReportGenerationResult _result;
    ScreenplayReportGenerationResult _repeated;
    ScreenplayReportGenerationResult _reversed;

    void Establish()
    {
        var contracts = LayeredSource.ContractsProject();
        _projects = [ReportProjects.WithSourcePaths(LayeredSource.ApplicationProject(contracts)), ReportProjects.WithSourcePaths(contracts)];
        _ordinary = new ScreenplayGenerator().Generate(_projects, _options);
    }

    void Because()
    {
        var generator = new ScreenplayReportGenerator();
        _result = generator.Generate(_projects, _options);
        _repeated = generator.Generate(_projects, _options);
        _reversed = generator.Generate(_projects.Reverse().ToArray(), _options);
    }

    [Fact] void should_leave_the_generated_text_unchanged() => _result.Generation.Source.ShouldEqual(_ordinary.Source);
    [Fact] void should_leave_the_recovered_model_unchanged() => JsonSerializer.Serialize(_result.Generation.Model).ShouldEqual(JsonSerializer.Serialize(_ordinary.Model));
    [Fact] void should_leave_the_generation_diagnostics_unchanged() => _result.Generation.Diagnostics.ShouldEqualInOrder(_ordinary.Diagnostics);
    [Fact] void should_emit_a_verified_report() => _result.Report!.Report!.Fingerprints.Semantic.ShouldNotBeNull();

    [Fact]
    void should_write_identical_report_bytes_on_a_second_run_and_with_reversed_projects()
    {
        var bytes = _result.Report!.CanonicalBytes;
        bytes.ShouldNotBeEmpty();
        new[] { _repeated, _reversed }.All(result => result.Report!.CanonicalBytes.SequenceEqual(bytes)).ShouldBeTrue();
    }
}
