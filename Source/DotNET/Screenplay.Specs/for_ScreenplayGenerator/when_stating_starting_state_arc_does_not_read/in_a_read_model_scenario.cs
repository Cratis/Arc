// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class in_a_read_model_scenario
{
    public static TheoryData<string, string, string> Cases => StartingStateScenarios.ReadModelCases;

    [Theory]
    [MemberData(nameof(Cases))]
    public void should_leave_out_the_scenario_and_name_the_call(string scenario, string addition, string call) =>
        LeftOutScenario.Assert(StartingStateScenarios.With(scenario, addition), call);
}
