// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class outside_establish : a_rejected_starting_state
{
    /// <inheritdoc/>
    protected override IEnumerable<(string Name, string Call, string? Location, (string Path, string Text)[] Sources)> Cases =>
        StartingStateScenarios.IndirectCases.Select(_ => (_.Addition, _.Call, LocationOf(_.Addition), StartingStateScenarios.With(_.Scenario, _.Addition)));

    static string? LocationOf(string addition) => addition switch
    {
        "helper" => "SeedProject",
        "constructor" or "helper object constructor" => "a constructor",
        "base Given" => "Given",
        "base When" => "When",
        _ => null
    };
}
