// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_uuids_in_a_collection : a_uuid_event_predicate
{
    [Theory]
    [InlineData(Uuid)]
    [InlineData(Uppercase)]
    public void should_state_forwarding_concept_elements_in_canonical_form(string text)
    {
        GenerateExpectation($"@event.Id.SequenceEqual([new ProjectId(Guid.Parse(\"{text}\"))])", "IEnumerable<ProjectId>", Concept, fixture: $"[new ProjectId(Guid.Parse(\"{text}\"))]");
        var lists = for_ScreenplayGenerator.given.StatedLists.Of(Result.Source, "id");
        lists.Count.ShouldEqual(2);
        lists.ShouldEachConformTo(list => list.SequenceEqual(for_ScreenplayGenerator.given.StatedLists.Quoted(Uuid)));
        AssertStated();
    }

    [Theory]
    [InlineData(Pii, false)]
    [InlineData(Encrypted, false)]
    [InlineData(NotAudited, false)]
    [InlineData(Pii, true)]
    [InlineData(Encrypted, true)]
    [InlineData(NotAudited, true)]
    public void should_not_reveal_a_marked_uuid_element(string mark, bool markProperty)
    {
        GenerateExpectation(
            $"@event.Id.SequenceEqual([{Constructed}])",
            "IEnumerable<ProjectId>",
            markProperty ? Concept : $"[{mark}] {Concept}",
            eventMark: markProperty ? mark : string.Empty);
        AssertRefused();
        AssertProtected();
    }

    [Theory]
    [InlineData(Pii)]
    [InlineData(Encrypted)]
    [InlineData(NotAudited)]
    public void should_not_reveal_a_marked_uuid_element_of_a_fixture(string mark)
    {
        GenerateExpectation($"@event.Id.SequenceEqual([{Constructed}])", "IEnumerable<ProjectId>", $"[{mark}] {Concept}", fixture: $"[{Constructed}]");
        AssertFixtureRefused();
        AssertProtected();
    }

    [Theory]
    [InlineData(Pii)]
    [InlineData(Encrypted)]
    [InlineData(NotAudited)]
    public void should_not_reveal_a_uuid_element_marked_on_what_its_concept_receives(string mark)
    {
        GenerateExpectation(
            $"@event.Id.SequenceEqual([{Constructed}])",
            "IEnumerable<ProjectId>",
            $"public record ProjectId([property: {mark}] Guid Raw) : ConceptAs<Guid>(Raw);",
            fixture: $"[{Constructed}]");
        AssertFixtureRefused();
        AssertProtected();
    }

    [Theory]
    [InlineData("public virtual bool Equals(ProjectId? other) => true; public override int GetHashCode() => 0;")]
    [InlineData("bool IEquatable<ProjectId>.Equals(ProjectId? other) => true;", ", IEquatable<ProjectId>")]
    public void should_not_state_elements_compared_by_authored_equality(string equality, string contract = "")
    {
        GenerateExpectation(
            $"@event.Id.SequenceEqual([{Constructed}])",
            "IEnumerable<ProjectId>",
            $"public record ProjectId(Guid Value) : ConceptAs<Guid>(Value){contract} {{ {equality} }}");
        AssertRefused();
    }

    [Fact]
    public void should_not_state_bare_guid_elements()
    {
        GenerateExpectation($"@event.Id.SequenceEqual([{Parsed}])", "IEnumerable<Guid>");
        AssertRefused();
    }

    [Fact]
    public void should_still_state_an_empty_collection()
    {
        GenerateExpectation("!@event.Id.Any()", "IEnumerable<ProjectId>", Concept, fixture: "[]");
        for_ScreenplayGenerator.given.StatedLists.Of(Result.Source, "id")[^1].ShouldBeEmpty();
        AssertStated();
    }
}
