// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public partial class from_a_command_scenario_with_another_sources_given
{
    const string ConceptValue = "hidden-source";
    const string ConceptCreation = "new OtherSourceId(\"" + ConceptValue + "\")";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_a_changing_conversion_without_repeating_its_value(bool held)
    {
        var scenario = Scenario.Replace("ForEventSource(\"other\")", $"ForEventSource({(held ? "_otherId" : ConceptCreation)})", StringComparison.Ordinal)
            .Replace("readonly EventSourceId _otherId = EventSourceId.New();", $"readonly EventSourceId _otherId = {ConceptCreation};", StringComparison.Ordinal);
        GenerateScenario(Slice + Concept("Input", "value.Value.ToUpperInvariant()"), scenario);

        AssertConceptRefused();
    }

    [Theory]
    [InlineData("value")]
    [InlineData("value.Value")]
    [InlineData("value.Value.ToString()")]
    public void should_state_a_source_that_forwards_its_value(string forwarded)
    {
        GenerateScenario(Slice + Concept("Input", forwarded), Scenario.Replace("ForEventSource(\"other\")", $"ForEventSource({ConceptCreation})", StringComparison.Ordinal));

        Result.Source.ShouldContain($"for \"{ConceptValue}\"");
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification).ShouldBeEmpty();
        AssertDocument();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_a_changing_constructor_even_when_the_source_matches_the_command(bool throughCommandMember)
    {
        var scenario = HeldCommandScenario()
            .Replace(
                "readonly RegisterAuthor _command = new(EventSourceId.New(), \"Claimed\");",
                $"static readonly OtherSourceId _id = {ConceptCreation}; readonly RegisterAuthor _command = new(_id, \"Claimed\");",
                StringComparison.Ordinal)
            .Replace("ForEventSource(_command.Id)", $"ForEventSource({(throughCommandMember ? "_command.Id" : "_id")})", StringComparison.Ordinal);
        GenerateScenario(Slice.Replace("[Key] string Id", "[Key] OtherSourceId Id", StringComparison.Ordinal) + Concept("Input.ToUpperInvariant()", "value.Value"), scenario);

        AssertConceptRefused();
    }

    static string Concept(string constructorValue, string conversionValue) => $$"""

        public record OtherSourceId(string Input) : Cratis.Concepts.ConceptAs<string>({{constructorValue}})
        {
            public static implicit operator EventSourceId(OtherSourceId value) => new({{conversionValue}});
        }
        """;

    void AssertConceptRefused()
    {
        Result.Model.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        var diagnostic = Assert.Single(Result.Diagnostics, diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
        diagnostic.Message.ShouldContain("OtherSourceId");
        diagnostic.Message.Contains(ConceptValue, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        Result.Source.Contains(ConceptValue, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        AssertDocument();
    }
}
