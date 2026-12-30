// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_a_uuid_literal : a_uuid_event_predicate
{
    const string Empty = "00000000-0000-0000-0000-000000000000";

    [Theory]
    [InlineData($"@event.Id == {ParsedUppercase}", "Guid", Parsed, Uuid)]
    [InlineData("@event.Id == new Guid(\"f5a0c7ef2e5f4c4d8d2562b477b75f4e\")", "Guid", Parsed, Uuid)]
    [InlineData("@event.Id == Guid.Empty", "Guid", "Guid.Empty", Empty)]
    [InlineData("@event.Id == Guid.Parse(IdText)", "Guid", Parsed, Uuid)]
    [InlineData($"({Parsed}) == (@event.Id)", "Guid", Parsed, Uuid)]
    [InlineData($"@event.Id == {Parsed}", "Guid?", Parsed, Uuid)]
    public void should_state_the_canonical_uuid(string predicate, string type, string fixture, string expected)
    {
        GenerateExpectation(predicate, type, fixture: fixture);
        AssertUuidStated(expected);
    }

    [Fact]
    public void should_state_the_uuid_named_by_a_readonly_field()
    {
        GenerateExpectation("@event.Id == Project", fixture: "Project");
        AssertUuidStated();
    }
}
