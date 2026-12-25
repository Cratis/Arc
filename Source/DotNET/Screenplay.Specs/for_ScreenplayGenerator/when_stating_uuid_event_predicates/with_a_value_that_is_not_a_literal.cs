// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_uuid_event_predicates;

[PerFactSpecificationLifecycle]
public class with_a_value_that_is_not_a_literal : a_uuid_event_predicate
{
    [Theory]
    [InlineData("@event.Id == Guid.NewGuid()", "Guid", "")]
    [InlineData("@event.Id == Guid.Parse(\"not-a-uuid\")", "Guid", "")]
    [InlineData("@event.Id == default(Guid)", "Guid", "")]
    [InlineData("@event.Id == Project", "Guid", "")]
    [InlineData("@event.Id == ProjectId.NotSet", "ProjectId", "public record ProjectId(Guid Value) : ConceptAs<Guid>(Value) { public static ProjectId NotSet { get; } = new(Guid.Empty); }")]
    public void should_leave_the_scenario_out(string predicate, string type, string declarations)
    {
        GenerateExpectation(predicate, type, declarations);
        AssertRefused();
    }

    [Fact]
    public void should_not_follow_a_local_value()
    {
        GenerateExpectation("@event.Id == project", assertionSetup: $"var project = {Parsed};");
        AssertRefused();
    }

    [Fact]
    public void should_not_follow_a_theory_value_into_a_parse_call()
    {
        GenerateExpectation("@event.Id == Guid.Parse(text)", assertionAttribute: $"[Theory, InlineData(\"{Uuid}\")]", assertionParameter: "string text");
        Result.Source.ShouldNotContain($"specification {ScenarioName}");
        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(ScreenplayDiagnosticCodes.SpecificationCasesNotFolded);
        AssertNoUuidDisclosed();
    }
}
