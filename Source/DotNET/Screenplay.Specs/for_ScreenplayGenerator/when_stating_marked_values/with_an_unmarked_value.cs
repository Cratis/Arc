// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public abstract class with_an_unmarked_value(MarkedScenarioValues setting) : a_generated_document
{
    (string Path, string Text)[] _sources;
    string _defaultSource;

    void Establish()
    {
        _sources = Command("Guid", Parse, assertion: EventAssertion);
        Generate(_sources);
        _defaultSource = Result.Source;
    }

    void Because() => Generate(new ScreenplayOptions { MarkedScenarioValues = setting }, _sources);

    [Fact] public void should_preserve_the_default_document() => Result.Source.ShouldEqual(_defaultSource);
    [Fact] public void should_state_the_unmarked_scenario() => Result.Source.ShouldContain($"specification {Name}");

    public class when_leaving_marked_values_out() : with_an_unmarked_value(MarkedScenarioValues.LeaveOut);

    public class when_keeping_marked_values() : with_an_unmarked_value(MarkedScenarioValues.Keep);
}
