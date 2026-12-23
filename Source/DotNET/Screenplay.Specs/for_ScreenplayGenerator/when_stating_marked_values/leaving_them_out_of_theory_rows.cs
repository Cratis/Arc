// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class leaving_them_out_of_theory_rows : a_generated_document
{
    [Fact]
    void should_leave_out_the_shared_scenario_and_its_rows()
    {
        var sources = Command("string", "name", Pii, scenario: "public abstract class registering(string name) : Specification");
        sources[1] = (sources[1].Path, sources[1].Text + $"\npublic class when_registering_first() : registering(\"{MarkedScenarioSources.Text}\");\npublic class when_registering_second() : registering(\"second-fixture\");");
        Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut }, sources);

        Result.Source.ShouldNotContain("specification ");
        Result.Source.ShouldNotContain(MarkedScenarioSources.Text);
        Result.Source.ShouldNotContain("second-fixture");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }
}
