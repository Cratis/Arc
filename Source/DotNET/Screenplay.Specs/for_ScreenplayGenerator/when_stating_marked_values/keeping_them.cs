// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class keeping_them : a_generated_document
{
    [Theory]
    [InlineData("string", "\"" + Text + "\"", Text)]
    [InlineData("int", "471123", "471123")]
    [InlineData("Guid", Parse, Uuid)]
    public void should_keep_marked_command_values_and_event_predicates(string type, string expression, string value)
    {
        Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.Keep }, Command(type, expression, Pii, Encrypted, assertion: EventAssertion));

        Result.Source.ShouldContain($"specification {Name}");
        Result.Source.ShouldContain(value);
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(value, StringComparison.OrdinalIgnoreCase));
    }

    public class with_a_computed_uuid : a_generated_document
    {
        (string Path, string Text)[] _sources;

        void Establish() => _sources = Command("Guid", "Guid.NewGuid()", Pii);

        void Because() => Generate(new ScreenplayOptions { MarkedScenarioValues = MarkedScenarioValues.Keep }, _sources);

        [Fact] void should_leave_out_the_scenario() => Result.Source.ShouldNotContain($"specification {Name}");
        [Fact] void should_report_the_refusal() => Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
    }
}
