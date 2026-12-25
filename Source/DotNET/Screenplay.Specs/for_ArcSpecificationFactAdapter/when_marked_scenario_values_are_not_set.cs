// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_marked_scenario_values_are_not_set : Specification
{
    DotNetAnalysisContext _context;
    AdapterContribution _result;

    void Establish()
    {
        var compilation = Analyzed.Compile(MarkedScenarioSources.ReadModelSource());
        var project = SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation);
        _context = new([project]);
    }

    void Because() => _result = new ArcSpecificationFactAdapter().Analyze(_context, new() { Module = "Projects", NamespaceSegmentsToSkip = 1 });

    [Fact] void should_leave_out_the_read_model_scenario() => _result.Facts.ShouldBeEmpty();
    [Fact] void should_report_the_refusal() => _result.Diagnostics.ShouldContain(diagnostic =>
        diagnostic.Code == "ARCSP0001" && diagnostic.Message.Contains("marked", StringComparison.Ordinal));
    [Fact] void should_not_repeat_the_marked_value() => _result.Diagnostics.ShouldNotContain(diagnostic =>
        diagnostic.Message.Contains(MarkedScenarioSources.Uuid, StringComparison.OrdinalIgnoreCase));
}
