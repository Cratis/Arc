// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_another_comparison : a_uuid_event_predicate
{
    [Theory]
    [InlineData($"@event.Id != {Parsed}", "Guid", "")]
    [InlineData($"!(@event.Id == {Parsed})", "Guid", "")]
    [InlineData($"@event.Id == {Parsed} || @event.Id == Guid.Empty", "Guid", "")]
    [InlineData($"@event.Id.Equals({Parsed})", "Guid", "")]
    [InlineData($"object.Equals(@event.Id, {Parsed})", "Guid", "")]
    [InlineData("@event.Id is Guid", "Guid", "")]
    [InlineData($"(Guid)@event.Id == {Parsed}", "ProjectId", Concept)]
    [InlineData($"@event.Id.Value == {Parsed}", "ProjectId", Concept)]
    public void should_leave_the_scenario_out(string predicate, string type, string declarations)
    {
        GenerateExpectation(predicate, type, declarations);
        AssertRefused();
        AssertNoUuidDisclosed();
    }
}
