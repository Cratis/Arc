// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_rendered_specifications;

[PerFactSpecificationLifecycle]
public class with_unproven_hoisted_values : given.a_scenario_with_hoisted_values
{
    const string Pii = "Cratis.Chronicle.Compliance.GDPR.PII";

    [Theory]
    [InlineData(ReferenceField, "static readonly Guid _reference = Guid.NewGuid();")]
    [InlineData(ReferenceField, "static Guid _reference = Guid.Parse(\"9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d\");")]
    [InlineData(NameField, NameField + " static when_a_trip_is_booked() { _name = new BookingName(\"Other\"); }")]
    [InlineData(TagsField, TagsField + " static when_a_trip_is_booked() { _tags[0] = \"snow\"; }")]
    [InlineData(TagsField, TagsField + " static when_a_trip_is_booked() { Array.Reverse(_tags); }")]
    [InlineData(TagsField, TagsField + " static readonly Mutator _mutator = new(_tags); class Mutator { public Mutator(string[] tags) => tags[0] = \"snow\"; }")]
    [InlineData(TagsField, TagsField + " static readonly Mutator _mutator = new(_tags); class Mutator { public Mutator(IEnumerable<string> tags) => ((string[])tags)[0] = \"snow\"; }")]
    [InlineData("2026-06-01T12:00:00Z", "2026-06-01T12:00:00")]
    [InlineData("2026-06-01T12:00:00Z", "12:00:00+02:00")]
    public void should_leave_the_scenario_out(string field, string replacement)
    {
        Scenario = Scenario.Replace(field, replacement, StringComparison.Ordinal);
        GenerateScenario();
        IsUnread.ShouldBeTrue();
    }

    [Fact]
    void should_keep_a_folder_between_the_slice_and_the_scenario_in_the_name()
    {
        Scenario = Scenario.Replace("Book.when_a_trip_is_booked;", "Book.first.when_a_trip_is_booked;", StringComparison.Ordinal);
        GenerateScenario();
        Specification!.Name.Contains("first", StringComparison.OrdinalIgnoreCase).ShouldBeTrue();
    }

    [Fact]
    void should_not_take_the_name_of_a_scenario_in_the_shared_context()
    {
        Scenario = Scenario.Replace("Book.when_a_trip_is_booked;", "Book.given.when_a_trip_is_booked;", StringComparison.Ordinal);
        GenerateScenario();
        Specification!.Name.ShouldNotEqual("ATripIsBooked");
    }

    [Theory]
    [InlineData("double")]
    [InlineData("float")]
    public void should_leave_out_a_number_the_field_rounds(string received)
    {
        Slice = Slice.Replace("Guid Reference", $"{received} Reference", StringComparison.Ordinal);
        Scenario = Scenario.Replace(ReferenceField, "static readonly float _reference = 16777217;", StringComparison.Ordinal);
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
    void should_leave_out_marked_text_when_marked_values_are_left_out()
    {
        MarkedValues = MarkedScenarioValues.LeaveOut;
        Common = Common.Replace(NameConcept, $"[{Pii}] {NameConcept}", StringComparison.Ordinal);
        GenerateScenario();
        AssertWithheld("Summer trip");
    }

    [Theory]
    [InlineData("[EventType]\npublic record TripBooked(BookingName Name, Guid Reference", "[EventType]\npublic record TripBooked(BookingName Name, [" + Pii + "] Guid Reference")]
    [InlineData("public record Book(BookingId Id, BookingName Name, Guid Reference", "public record Book(BookingId Id, BookingName Name, [" + Pii + "] Guid Reference")]
    public void should_leave_out_a_marked_uuid(string declaration, string marked)
    {
        MarkedValues = MarkedScenarioValues.LeaveOut;
        Slice.ShouldContain(declaration);
        Slice = Slice.Replace(declaration, marked, StringComparison.Ordinal);
        GenerateScenario();
        AssertWithheld("9b1deb4d");
    }

    [Fact]
    void should_leave_out_a_marked_event_uuid_without_a_setting()
    {
        Slice = Slice.Replace("TripBooked(BookingName Name, Guid Reference", $"TripBooked(BookingName Name, [{Pii}] Guid Reference", StringComparison.Ordinal);
        GenerateScenario();
        AssertWithheld("9b1deb4d");
    }

    void AssertWithheld(string value)
    {
        IsUnread.ShouldBeTrue();
        Result.Source.ShouldNotContain(value);
        Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(value, StringComparison.Ordinal)).ShouldBeFalse();
    }
}
