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
}
