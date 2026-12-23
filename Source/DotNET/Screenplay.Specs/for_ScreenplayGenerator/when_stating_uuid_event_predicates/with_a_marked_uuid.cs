// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

public class with_a_marked_uuid : a_uuid_event_predicate
{
    [Theory]
    [InlineData(Pii)]
    [InlineData(Encrypted)]
    [InlineData(NotAudited)]
    public void should_not_reveal_a_uuid_from_a_marked_property(string mark)
    {
        GenerateExpectation($"@event.Id == {ParsedUppercase}", eventMark: mark);
        AssertRefused();
        AssertNoUuidDisclosed();
    }

    [Theory]
    [InlineData(Pii, "ProjectId")]
    [InlineData(Encrypted, "ProjectId")]
    [InlineData(NotAudited, "ProjectId")]
    [InlineData(Pii, "Guid")]
    public void should_not_reveal_a_uuid_read_through_a_marked_concept(string mark, string propertyType)
    {
        GenerateExpectation($"@event.Id == {Constructed}", propertyType, $"[{mark}] {Concept}");
        AssertRefused();
        AssertNoUuidDisclosed();
    }

    [Theory]
    [InlineData(Pii)]
    [InlineData(Encrypted)]
    [InlineData(NotAudited)]
    public void should_not_reveal_a_uuid_marked_on_what_its_concept_receives(string mark)
    {
        GenerateExpectation($"@event.Id == {Constructed}", "ProjectId", $"public record ProjectId([property: {mark}] Guid Raw) : ConceptAs<Guid>(Raw);");
        AssertRefused();
        AssertNoUuidDisclosed();
    }

    [Theory]
    [InlineData(Constructed, "")]
    [InlineData($"(ProjectId){Parsed}", "public static explicit operator ProjectId(Guid value) => new(value);")]
    public void should_not_reveal_a_uuid_marked_further_along_the_constructors(string value, string conversion)
    {
        GenerateExpectation(
            $"@event.Id == {value}",
            "ProjectId",
            $$"""
            public record ProjectId(Guid Input) : BaseId(Input) { {{conversion}} }
            public record BaseId([property: {{Pii}}] Guid Raw) : ConceptAs<Guid>(Raw);
            """);
        AssertRefused();
        AssertNoUuidDisclosed();
    }

    [Fact]
    public void should_not_reveal_a_fixture_uuid_marked_on_what_its_concept_receives()
    {
        GenerateExpectation($"@event.Id == {Constructed}", "ProjectId", $"public record ProjectId([property: {Pii}] Guid Raw) : ConceptAs<Guid>(Raw);", fixture: Constructed);
        AssertFixtureRefused();
        AssertNoUuidDisclosed();
    }
}
