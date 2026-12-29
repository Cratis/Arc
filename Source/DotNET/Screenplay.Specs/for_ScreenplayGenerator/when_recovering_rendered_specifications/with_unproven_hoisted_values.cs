// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

public class with_unproven_hoisted_values : given.a_scenario_with_hoisted_values
{
    [Theory]
    [InlineData(ReferenceField, "static readonly Guid _reference = Guid.NewGuid();")]
    [InlineData(ReferenceField, "static Guid _reference = Guid.Parse(\"9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d\");")]
    [InlineData(NameField, NameField + " static when_a_trip_is_booked() { _name = new BookingName(\"Other\"); }")]
    [InlineData(TagsField, TagsField + " static when_a_trip_is_booked() { _tags[0] = \"snow\"; }")]
    [InlineData(TagsField, TagsField + " static when_a_trip_is_booked() { Array.Reverse(_tags); }")]
    public void should_leave_the_scenario_out(string field, string replacement)
    {
        Scenario = Scenario.Replace(field, replacement, StringComparison.Ordinal);
        GenerateScenario();
        IsUnread.ShouldBeTrue();
    }

    [Fact]
    void should_leave_out_a_value_compared_by_authored_equality()
    {
        Common = Common.Replace(NameConcept, "public record BookingName(string Value) : ConceptAs<string>(Value) { public virtual bool Equals(BookingName? other) => true; public override int GetHashCode() => 0; }", StringComparison.Ordinal);
        GenerateScenario();
        IsUnread.ShouldBeTrue();
    }

    [Fact]
    void should_not_disclose_a_marked_value()
    {
        Common = Common.Replace(NameConcept, "[Cratis.Chronicle.Compliance.GDPR.PII] " + NameConcept, StringComparison.Ordinal);
        GenerateScenario();
        IsUnread.ShouldBeTrue();
        Result.Source.ShouldNotContain("Summer trip");
        Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains("Summer trip", StringComparison.Ordinal)).ShouldBeFalse();
    }
}
