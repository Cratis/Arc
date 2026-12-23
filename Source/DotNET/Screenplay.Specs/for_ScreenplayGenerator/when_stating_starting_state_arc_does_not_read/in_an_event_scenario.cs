// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class in_an_event_scenario : a_rejected_starting_state
{
    /// <inheritdoc/>
    protected override IEnumerable<(string Name, string Call, string? Location, (string Path, string Text)[] Sources)> Cases =>
    [
        ("AppendOnce", "AppendOnce", null, StartingStateScenarios.With("event", "AppendOnce")),
        ("arrange through When", "Events", null, StartingStateScenarios.With("event", "arrange through When"))
    ];
}
