// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_a_hoisted_array_given_to_an_array : given.a_scenario_with_hoisted_values
{
    void Establish() => Slice = Slice.Replace("DateTimeOffset Due, IEnumerable<string> Tags)\n{", "DateTimeOffset Due, string[] Tags)\n{", StringComparison.Ordinal);

    void Because() => GenerateScenario();

    [Fact] void should_give_the_command_an_array() => Slice.ShouldContain("string[] Tags");
    [Fact] void should_read_the_whole_scenario() => Specification.ShouldNotBeNull();
}
