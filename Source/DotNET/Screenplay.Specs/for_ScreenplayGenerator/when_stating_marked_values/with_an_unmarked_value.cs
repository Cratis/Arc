// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class with_an_unmarked_value : a_generated_document
{
    [Theory]
    [InlineData(MarkedScenarioValues.LeaveOut)]
    [InlineData(MarkedScenarioValues.Keep)]
    public void should_preserve_the_default_document(MarkedScenarioValues setting)
    {
        var sources = Command("Guid", Parse, assertion: EventAssertion);
        Generate(sources);
        var defaultSource = Result.Source;
        defaultSource.ShouldContain($"specification {Name}");

        Generate(new ScreenplayOptions { MarkedScenarioValues = setting }, sources);
        Result.Source.ShouldEqual(defaultSource);
    }
}
