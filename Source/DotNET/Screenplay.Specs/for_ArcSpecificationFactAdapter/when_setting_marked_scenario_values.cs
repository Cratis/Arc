// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;
using Cratis.Arc.Screenplay.Generation;
using Cratis.Screenplay.Generation.DotNet;

namespace Cratis.Arc.Screenplay.for_ArcSpecificationFactAdapter;

public class when_setting_marked_scenario_values
{
    [Theory]
    [InlineData(MarkedScenarioValues.Keep)]
    [InlineData(MarkedScenarioValues.LeaveOut)]
    public void should_set_whether_to_contribute_a_marked_seed_source(MarkedScenarioValues choice)
    {
        var compilation = Analyzed.Compile(MarkedScenarioSources.ReadModelSource());
        var project = SourceProjects.Create("Projects", DotNetProjectRole.Application, compilation);
        var result = new ArcSpecificationFactAdapter { MarkedScenarioValues = choice }.Analyze(new DotNetAnalysisContext([project]), new() { Module = "Projects", NamespaceSegmentsToSkip = 1 });

        (result.Facts.Count != 0).ShouldEqual(choice == MarkedScenarioValues.Keep);
        result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(MarkedScenarioSources.Uuid, StringComparison.OrdinalIgnoreCase));
    }
}
