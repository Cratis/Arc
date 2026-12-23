// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class with_a_method_arc_does_not_know
{
    [Fact]
    public void should_leave_out_the_scenario_and_name_the_call() =>
        LeftOutScenario.Assert(StartingStateScenarios.With("command", "unknown method"), "ConfigureNewState");
}
