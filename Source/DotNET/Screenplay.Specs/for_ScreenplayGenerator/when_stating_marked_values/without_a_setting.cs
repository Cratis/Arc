// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values.MarkedScenarioSources;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class without_a_setting : a_generated_document
{
    [Theory]
    [InlineData("string", "\"" + Text + "\"", Text)]
    [InlineData("int", "471123", "471123")]
    [InlineData("List<string>", "[\"" + Text + "\"]", Text)]
    [InlineData("List<int>", "[471123]", "471123")]
    [InlineData("List<string>", "[]", "[]")]
    public void should_keep_marked_command_and_seed_values(string type, string expression, string value)
    {
        const string Given = "async Task Establish() => await _scenario.Given.ForEventSource(\"project\").Events(new ProjectRegistered(VALUE));";
        Generate(Command(type, expression, Pii, Encrypted, given: Given));

        Result.Source.ShouldContain($"specification {Name}");
        Result.Source.ShouldContain(value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_leave_out_marked_uuid_fixtures_and_predicates(bool predicate)
    {
        Generate(predicate
            ? Command("Guid", Parse, eventMark: Pii, assertion: EventAssertion, action: "new RegisterProject(\"project\", Guid.Empty)")
            : Command("Guid", Parse, Pii));

        Result.Source.ShouldNotContain($"specification {Name}");
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(Uuid, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("ProjectId ProjectId", Uuid)]
    [InlineData("ProjectName Name", "Screenplay")]
    public void should_keep_marked_query_arguments_and_results(string property, string value)
    {
        Generate(new ScreenplayOptions { Module = "Projects", SegmentsToSkip = 1 }, Query(property));

        Result.Source.ShouldContain($"specification {QueryName}");
        Result.Source.ShouldContain(value);
    }
}
