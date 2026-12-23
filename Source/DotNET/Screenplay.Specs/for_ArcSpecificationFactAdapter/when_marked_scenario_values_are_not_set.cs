// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_marked_scenario_values_are_not_set
{
    [Fact]
    void should_continue_to_leave_out_a_read_model_with_a_marked_event_source()
    {
        var compilation = Analyzed.Compile(MarkedScenarioSources.ReadModelSource());
        var project = SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation);
        var result = new ArcSpecificationFactAdapter().Analyze(new DotNetAnalysisContext([project]), new() { Module = "Projects", NamespaceSegmentsToSkip = 1 });

        result.Facts.ShouldBeEmpty();
        result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == "ARCSP0001" && diagnostic.Message.Contains("marked", StringComparison.Ordinal));
        result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(MarkedScenarioSources.Uuid, StringComparison.OrdinalIgnoreCase));
    }
}
