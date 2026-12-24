// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public partial class from_a_command_scenario_with_another_sources_given
{
    const string GuidSource = "System.Guid.Parse(\"AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE\")";
    const string CanonicalGuidSource = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee";
    const string TextSource = "new EventSourceId(\"" + ConceptValue + "\")";

    public class with_forwarded_source_text : Specification
    {
        (SourceConversionDocument Document, string Text)[] _forwarded;
        SourceConversionDocument[] _unproven;
        (SourceConversionDocument Document, string Text)[] _marked;

        void Because()
        {
            _forwarded =
            [
                (TextProjection("System.Guid", GuidSource, "value.ToString()"), CanonicalGuidSource),
                (TextProjection("EventSourceId", TextSource, "value.Value"), ConceptValue),
                (TextProjection("EventSourceId", "new EventSourceId(\"AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE\")", "value.Value"), "AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE")
            ];
            _unproven =
            [
                TextProjection("System.Guid", GuidSource, "value.ToString(\"N\")"),
                TextProjection("System.Guid", GuidSource, "value.ToString(null)"),
                TextProjection("System.Guid", GuidSource, "System.Guid.Empty.ToString()"),
                TextProjection("EventSourceId", TextSource, "EventSourceId.Unspecified.Value"),
                TextProjection("decimal", "42.9m", "value.ToString()")
            ];
            _marked =
            [
                (TextProjection("System.Guid", GuidSource, "value.ToString()", "[property: Cratis.Chronicle.Compliance.GDPR.PII] "), CanonicalGuidSource),
                (TextProjection("EventSourceId", TextSource, "value.Value", "[property: Cratis.Chronicle.ProtectedValues.Encrypted] "), ConceptValue),
                (TextProjection("EventSourceId", TextSource, "value.Value", "[property: Cratis.Arc.Chronicle.Commands.NotAudited] "), ConceptValue)
            ];
        }

        [Fact]
        public void should_state_the_text_forwarded_by_a_conversion()
        {
            foreach (var (document, text) in _forwarded)
            {
                document.AssertStatedSource(text);
            }
        }

        [Fact]
        public void should_refuse_a_conversion_that_does_not_prove_it_forwards_the_parameters_text()
        {
            foreach (var document in _unproven)
            {
                document.AssertSourceWithheld();
            }
        }

        [Fact]
        public void should_not_state_text_forwarded_into_a_marked_concept()
        {
            foreach (var (document, _) in _marked)
            {
                document.AssertSourceWithheld();
            }
        }

        [Fact]
        public void should_not_disclose_text_forwarded_into_a_marked_concept()
        {
            foreach (var (document, text) in _marked)
            {
                document.AssertNotDisclosed(text);
            }
        }
    }

    static SourceConversionDocument TextProjection(string parameter, string input, string argument, string attribute = "")
    {
        var concept = $$"""

            public record OtherSourceId({{attribute}}string Raw) : Cratis.Concepts.ConceptAs<string>(Raw)
            {
                public static implicit operator OtherSourceId({{parameter}} value) => new({{argument}});
                public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value);
            }
            """;
        var scenario = Scenario.Replace("ForEventSource(\"other\")", $"ForEventSource((OtherSourceId){input})", StringComparison.Ordinal);
        return SourceConversionDocument.GenerateFor(ScenarioSources(Slice + concept, scenario));
    }
}
