// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_a_concept : a_uuid_event_predicate
{
    const string Conversion = "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value) { public static explicit operator ProjectId(Guid value) => new(value); }";

    [Theory]
    [InlineData($"@event.Id == {Constructed}", "ProjectId", Concept, Constructed)]
    [InlineData($"@event.Id == (ProjectId){Parsed}", "ProjectId", Conversion, Constructed)]
    [InlineData($"@event.Id == {Parsed}", "ProjectId", Concept, Constructed)]
    [InlineData($"@event.Id == {Constructed}", "Guid", Concept, Parsed)]
    public void should_state_the_uuid_when_equality_is_preserved(string predicate, string type, string declarations, string fixture)
    {
        GenerateExpectation(predicate, type, declarations, fixture);
        AssertUuidStated();
    }
}
