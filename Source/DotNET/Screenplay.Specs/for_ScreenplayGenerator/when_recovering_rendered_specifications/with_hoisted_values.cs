// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_hoisted_values : given.a_scenario_with_hoisted_values
{
    void Because() => GenerateScenario();

    [Fact] void should_read_the_whole_scenario() => Result.Diagnostics.Where(diagnostic => diagnostic.Code == "SP0039").Select(diagnostic => diagnostic.Message).ShouldBeEmpty();
    [Fact] void should_keep_the_authored_name() => Specification!.Name.ShouldEqual("ATripIsBooked");
    [Fact] void should_state_the_text_in_the_command() => CommandValue("Name").ShouldEqual("Summer trip");
    [Fact] void should_state_the_uuid_in_the_command() => CommandValue("Reference").ShouldEqual("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d");
    [Fact] void should_state_the_date_in_the_command() => CommandValue("Starts").ShouldEqual("2026-07-01");
    [Fact] void should_state_the_time_in_the_command() => CommandValue("Due").ShouldEqual("2026-06-01T12:00:00Z");
    [Fact] void should_state_the_collection_in_the_command() => ((IEnumerable<object?>)CommandValue("Tags")!).ShouldEqual(["sun", "sea"]);
    [Fact] void should_state_the_text_in_the_event() => EventValue("Name").ShouldEqual("Summer trip");
    [Fact] void should_state_the_uuid_in_the_event() => EventValue("Reference").ShouldEqual("9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d");
    [Fact] void should_state_the_date_in_the_event() => EventValue("Starts").ShouldEqual("2026-07-01");
    [Fact] void should_state_the_time_in_the_event() => EventValue("Due").ShouldEqual("2026-06-01T12:00:00Z");
    [Fact] void should_state_the_collection_in_the_event() => ((IEnumerable<object?>)EventValue("Tags")!).ShouldEqual(["sun", "sea"]);

    object? CommandValue(string property) => Value(Specification!.When!.Values, property);
    object? EventValue(string property) => Value(Specification!.Then.Single().Values, property);
    static object? Value(IEnumerable<PropertyMappingModel> values, string property) => ((LiteralSource)values.Single(value => value.Property == property).Source).Value;
}
