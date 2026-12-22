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
        GenerateScenario(Slice + Concept("Input", "new(value.Value.ToUpperInvariant())"), scenario);

        AssertConceptRefused();
    }

    [Theory]
    [InlineData("new(value)")]
    [InlineData("new(value.Value)")]
    [InlineData("new(value.Value.ToString())")]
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
        GenerateScenario(Slice.Replace("[Key] string Id", "[Key] OtherSourceId Id", StringComparison.Ordinal) + Concept("Input.ToUpperInvariant()", "new(value.Value)"), scenario);

        AssertConceptRefused();
    }

    [Theory]
    [InlineData("new OtherSourceId(Text)", "EventSourceId")]
    [InlineData("(EventSourceId)(OtherSourceId)Text", null)]
    [InlineData("Text", "EventSourceId<System.Guid>")]
    public void should_state_the_canonical_uuid_when_the_source_is_converted(string expression, string? heldType)
    {
        const string uuidText = "\"AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE\"";
        const string concept = """

            public record OtherSourceId(System.Guid Input) : Cratis.Concepts.ConceptAs<System.Guid>(Input)
            {
                public OtherSourceId(string value) : this(System.Guid.Parse(value)) { }
                public static implicit operator OtherSourceId(string value) => new(value);
                public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value.ToString());
            }
            """;
        var source = expression.Replace("Text", uuidText, StringComparison.Ordinal);
        var scenario = Scenario.Replace("ForEventSource(\"other\")", $"ForEventSource({(heldType is null ? source : "_otherId")})", StringComparison.Ordinal);
        if (heldType is not null)
        {
            scenario = scenario.Replace("readonly EventSourceId _otherId = EventSourceId.New();", $"readonly {heldType} _otherId = {source};", StringComparison.Ordinal);
        }

        GenerateScenario(Slice + concept, scenario);

        Result.Source.ShouldContain("for \"aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee\"");
        AssertDocument();
    }

    [Theory]
    [InlineData("int", "(int)42.9")]
    [InlineData("ulong", "42UL")]
    public void should_state_the_exact_integral_value(string backing, string argument)
    {
        var concept = $$"""

            public record OtherSourceId({{backing}} Input) : Cratis.Concepts.ConceptAs<{{backing}}>(Input)
            {
                public static implicit operator EventSourceId(OtherSourceId value) => value.Value.ToString();
            }
            """;
        var slice = Slice.Replace("[Key] string Id", "[Key] long Id", StringComparison.Ordinal) + concept;
        var scenario = Scenario.Replace("RegisterAuthor(\"current\",", "RegisterAuthor(43L,", StringComparison.Ordinal)
            .Replace("ForEventSource(\"other\")", $"ForEventSource(new OtherSourceId({argument}))", StringComparison.Ordinal);
        GenerateScenario(slice, scenario);

        Result.Source.ShouldContain("for 42");
        AssertDocument();
    }

    static string Concept(string constructorValue, string conversionValue) => $$"""

        public record OtherSourceId(string Input) : Cratis.Concepts.ConceptAs<string>({{constructorValue}})
        {
            public static implicit operator EventSourceId(OtherSourceId value) => {{conversionValue}};
        }
        """;

    void AssertConceptRefused()
    {
        Result.Model.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        var diagnostic = Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
        diagnostic.Message.ShouldContain("OtherSourceId");
        diagnostic.Message.Contains(ConceptValue, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        Result.Source.Contains(ConceptValue, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        AssertDocument();
    }
}
