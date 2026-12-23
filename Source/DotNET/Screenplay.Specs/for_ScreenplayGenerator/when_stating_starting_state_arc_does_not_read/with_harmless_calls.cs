// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_starting_state_arc_does_not_read;

public class with_harmless_calls
{
    public static TheoryData<string, string> Cases => StartingStateScenarios.HarmlessCases;

    [Theory]
    [MemberData(nameof(Cases))]
    public void should_keep_the_same_document(string scenario, string addition)
    {
        var baseline = LeftOutScenario.Generate(StartingStateScenarios.With(scenario));
        var changed = LeftOutScenario.Generate(StartingStateScenarios.With(scenario, addition));

        Assert.Single(baseline.Model.Slices.SelectMany(_ => _.Specifications));
        changed.Source.ShouldEqual(baseline.Source);
        changed.Diagnostics.ShouldBeEmpty();
    }
}
