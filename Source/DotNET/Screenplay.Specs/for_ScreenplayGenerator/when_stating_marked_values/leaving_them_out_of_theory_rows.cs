// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class leaving_them_out_of_theory_rows : a_generated_document
{
    (string Path, string Text)[] _sources;

    void Establish()
    {
        _sources = Command("string", "name", Pii, scenario: "public abstract class registering(string name) : Specification");
        _sources[1] = (_sources[1].Path, _sources[1].Text + $"\npublic class when_registering_first() : registering(\"{MarkedScenarioSources.Text}\");\npublic class when_registering_second() : registering(\"second-fixture\");");
    }

    void Because() => Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.LeaveOut }, _sources);

    [Fact] void should_leave_out_the_shared_scenario() => Result.Source.ShouldNotContain("specification ");
    [Fact] void should_not_state_the_first_row() => Result.Source.ShouldNotContain(MarkedScenarioSources.Text);
    [Fact] void should_not_state_the_second_row() => Result.Source.ShouldNotContain("second-fixture");
    [Fact] void should_not_report_either_row() => Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(MarkedScenarioSources.Text, StringComparison.Ordinal) || diagnostic.Message.Contains("second-fixture", StringComparison.Ordinal)).ShouldBeFalse();
    [Fact] void should_report_the_refusal() => Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
}
