// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public partial class from_a_command_scenario_with_another_sources_given
{
    const string GuidSource = "System.Guid.Parse(\"AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE\")";
    const string CanonicalGuidSource = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee";
    const string TextSource = "new EventSourceId(\"" + ConceptValue + "\")";

    [Theory]
    [InlineData("System.Guid", GuidSource, "value.ToString()", CanonicalGuidSource)]
    [InlineData("EventSourceId", TextSource, "value.Value", ConceptValue)]
    [InlineData("EventSourceId", "new EventSourceId(\"AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE\")", "value.Value", "AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE")]
    public void should_state_the_text_forwarded_by_a_conversion(string parameter, string input, string argument, string expected)
    {
        GenerateTextProjection(parameter, input, argument, string.Empty);

        AssertStatedSource(expected);
    }

    [Theory]
    [InlineData("System.Guid", GuidSource, "value.ToString(\"N\")")]
    [InlineData("System.Guid", GuidSource, "value.ToString(null)")]
    [InlineData("System.Guid", GuidSource, "System.Guid.Empty.ToString()")]
    [InlineData("EventSourceId", TextSource, "EventSourceId.Unspecified.Value")]
    [InlineData("decimal", "42.9m", "value.ToString()")]
    public void should_refuse_a_conversion_that_does_not_prove_it_forwards_the_parameters_text(string parameter, string input, string argument)
    {
        GenerateTextProjection(parameter, input, argument, string.Empty);

        AssertSourceWithheld();
    }

    [Theory]
    [InlineData(true, "Cratis.Chronicle.Compliance.GDPR.PII")]
    [InlineData(false, "Cratis.Chronicle.ProtectedValues.Encrypted")]
    [InlineData(false, "Cratis.Arc.Chronicle.Commands.NotAudited")]
    public void should_not_state_text_forwarded_into_a_marked_concept(bool fromGuid, string marking)
    {
        var attribute = $"[property: {marking}] ";
        if (fromGuid)
        {
            GenerateTextProjection("System.Guid", GuidSource, "value.ToString()", attribute);
        }
        else
        {
            GenerateTextProjection("EventSourceId", TextSource, "value.Value", attribute);
        }

        var secret = fromGuid ? CanonicalGuidSource : ConceptValue;

        AssertSourceWithheld();
        Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(secret, StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
        Result.Source.Contains(secret, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
    }

    void GenerateTextProjection(string parameter, string input, string argument, string attribute)
    {
        var concept = $$"""

            public record OtherSourceId({{attribute}}string Raw) : Cratis.Concepts.ConceptAs<string>(Raw)
            {
                public static implicit operator OtherSourceId({{parameter}} value) => new({{argument}});
                public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value);
            }
            """;
        GenerateScenario(Slice + concept, Scenario.Replace("ForEventSource(\"other\")", $"ForEventSource((OtherSourceId){input})", StringComparison.Ordinal));
    }
}
