// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class in_an_event_scenario
{
    [Theory]
    [InlineData("AppendOnce", "AppendOnce")]
    [InlineData("arrange through When", "Events")]
    public void should_leave_out_the_scenario_and_name_the_call(string addition, string call) =>
        LeftOutScenario.Assert(StartingStateScenarios.With("event", addition), call);
}
