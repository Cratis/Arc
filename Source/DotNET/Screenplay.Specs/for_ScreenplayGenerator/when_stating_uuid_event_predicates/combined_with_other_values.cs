// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class combined_with_other_values : a_uuid_event_predicate
{
    const string IdEquality = $"@event.Id == {Parsed}";
    const string LabelEquality = "@event.Label == \"Screenplay\"";

    void GenerateWithLabel(string predicate) => GenerateExpectation(
        predicate, fixture: Parsed, extraEventProperty: ", string Label", extraEventValue: ", \"Screenplay\"");

    [Fact]
    public void should_state_the_uuid_alongside_the_string()
    {
        GenerateWithLabel($"{IdEquality} && {LabelEquality}");
        AssertUuidStated();
        Result.Source.ShouldContain("label = \"Screenplay\"");
    }

    [Theory]
    [InlineData($"{IdEquality} && {IdEquality} && {LabelEquality}")]
    [InlineData(IdEquality)]
    public void should_not_state_a_partial_or_repeated_expectation(string predicate)
    {
        GenerateWithLabel(predicate);
        Result.Source.ShouldNotContain($"specification {ScenarioName}");
        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(ScreenplayDiagnosticCodes.UnreadableSpecification);
    }
}
