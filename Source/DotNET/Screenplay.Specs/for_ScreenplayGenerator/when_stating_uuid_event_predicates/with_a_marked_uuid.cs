// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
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
        AssertProtected();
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
        AssertProtected();
    }

    [Theory]
    [InlineData(Pii)]
    [InlineData(Encrypted)]
    [InlineData(NotAudited)]
    public void should_not_reveal_a_uuid_marked_on_what_its_concept_receives(string mark)
    {
        GenerateExpectation($"@event.Id == {Constructed}", "ProjectId", $"public record ProjectId([property: {mark}] Guid Raw) : ConceptAs<Guid>(Raw);");
        AssertRefused();
        AssertProtected();
    }

    [Theory]
    [InlineData(Constructed, "")]
    [InlineData($"(ProjectId){Parsed}", "public static explicit operator ProjectId(Guid value) => new(value);")]
    public void should_not_reveal_a_uuid_marked_further_along_the_constructors(string value, string conversion)
    {
        var concepts = $$"""
            public record ProjectId(Guid Input) : BaseId(Input) { {{conversion}} }
            public record BaseId([property: {{Pii}}] Guid Raw) : ConceptAs<Guid>(Raw);
            """;

        GenerateExpectation($"@event.Id == {value}", "ProjectId", concepts);
        AssertRefused();
        AssertProtected();
    }

    [Theory]
    [InlineData(Constructed)]
    [InlineData($"(ProjectId){Parsed}")]
    public void should_state_the_uuid_when_nothing_along_the_constructors_is_marked(string value)
    {
        const string Concepts = """
            public record ProjectId(Guid Input) : BaseId(Input) { public static explicit operator ProjectId(Guid value) => new(value); }
            public record BaseId(Guid Raw) : ConceptAs<Guid>(Raw);
            """;

        GenerateExpectation($"@event.Id == {value}", "ProjectId", Concepts, fixture: Constructed);
        AssertUuidStated();
    }

    [Fact]
    public void should_not_reveal_a_uuid_held_by_a_marked_property_with_another_name()
    {
        const string MarkedCopy = $"public record ProjectId(Guid Raw) : ConceptAs<Guid>(Raw) {{ [{Pii}] public Guid Secret {{ get; }} = Raw; }}";

        GenerateExpectation($"@event.Id == {Constructed}", "ProjectId", MarkedCopy);
        AssertRefused();
        AssertProtected();
    }

    [Fact]
    public void should_not_reveal_a_fixture_uuid_marked_on_what_its_concept_receives()
    {
        GenerateExpectation($"@event.Id == {Constructed}", "ProjectId", $"public record ProjectId([property: {Pii}] Guid Raw) : ConceptAs<Guid>(Raw);", fixture: Constructed);
        AssertFixtureRefused();
        AssertProtected();
    }
}
