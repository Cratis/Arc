// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class outside_establish
{
    [Theory]
    [InlineData("base context", "AppendOnce", null)]
    [InlineData("helper", "Events", "SeedProject")]
    [InlineData("extension helper", "AppendOnce", null)]
    [InlineData("constructor", "Events", "a constructor")]
    public void should_leave_out_the_scenario_and_name_the_call(string addition, string call, string? location)
    {
        var diagnostic = LeftOutScenario.Assert(StartingStateScenarios.With("command", addition), call);
        if (location is not null)
        {
            diagnostic.Message.ShouldContain(location);
        }
    }
}
