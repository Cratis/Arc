// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public partial class from_a_command_scenario_with_another_sources_given
{
    const string FreshSource = "EventSourceId.New()";
    const string NarrowedSource = "(OtherSourceId)42.9";
    const string NumericSourceConcept = """

        public enum ExampleSource { Named = 42 }

        public record OtherSourceId({{Mark}}int Raw) : Cratis.Concepts.ConceptAs<int>(Raw)
        {
            public static implicit operator OtherSourceId(int value) => new(value);
            public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value.ToString());
        }
        """;

    public class with_numeric_conversion_operands : Specification
    {
        SourceConversionDocument[] _folded;
        SourceConversionDocument[] _unproven;

        void Because()
        {
            _folded =
            [
                NumericSource(NarrowedSource),
                NumericSource("_otherId", NarrowedSource),
                NumericSource("checked((OtherSourceId)42.9m)"),
                NumericSource("(OtherSourceId)(int)ExampleSource.Named"),
                NumericSource("unchecked((OtherSourceId)4294967338L)")
            ];
            _unproven =
            [
                NumericSource("unchecked((OtherSourceId)1e100)"),
                NumericSource("checked((OtherSourceId)Overflow)")
            ];
        }

        [Fact]
        public void should_state_the_value_actually_passed_to_the_operator()
        {
            foreach (var document in _folded)
            {
                document.AssertStatedSource(42);
            }
        }

        [Fact]
        public void should_not_state_an_unprovable_numeric_operand()
        {
            foreach (var document in _unproven)
            {
                document.AssertSourceWithheld();
            }
        }
    }

    public class with_a_method_group_conversion_operand : Specification
    {
        const string Conversion = """

            public record OtherSourceId(string Value) : Cratis.Concepts.ConceptAs<string>(Value)
            {
                public static implicit operator OtherSourceId(System.Func<string> value) => new(value());
                public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value);
                public static string Read() => "hidden-source";
            }
            """;

        SourceConversionDocument _document;

        void Because()
        {
            var scenario = Scenario.Replace("ForEventSource(\"other\")", "ForEventSource((OtherSourceId)OtherSourceId.Read)", StringComparison.Ordinal);
            _document = SourceConversionDocument.GenerateFor(ScenarioSources(Slice + Conversion, scenario));
        }

        [Fact] public void should_not_invoke_a_method_group_to_read_the_operand() => _document.AssertSourceWithheld();
    }

    public class with_nullable_conversion_operands : Specification
    {
        const string Expression = "(OtherSourceId)(int)(long?)4294967338L";
        SourceConversionDocument _unmarked;
        SourceConversionDocument _marked;
        SourceConversionDocument _wrapped;

        void Because()
        {
            _unmarked = NumericSource(Expression);
            _marked = NumericSource(Expression, mark: "[property: Cratis.Chronicle.Compliance.GDPR.PII] ");
            _wrapped = NumericSource("(EventSourceId)((OtherSourceId)(int)(int?)(long?)4294967338L)");
        }

        [Fact] public void should_withhold_an_unproven_nullable_operand() => _unmarked.AssertSourceWithheld();

        [Fact] public void should_withhold_a_marked_nullable_operand() => _marked.AssertSourceWithheld();

        [Fact] public void should_withhold_a_nullable_lift_inside_an_explicit_wrapper() => _wrapped.AssertSourceWithheld();

        [Fact] public void should_not_disclose_a_marked_nullable_operand() => _marked.AssertNotDisclosed("4294967338");
    }

    static SourceConversionDocument NumericSource(string expression, string initializer = FreshSource, string mark = "")
    {
        var slice = Slice.Replace("[Key] string Id", "[Key] int Id", StringComparison.Ordinal) + NumericSourceConcept.Replace("{{Mark}}", mark, StringComparison.Ordinal);
        var scenario = Scenario.Replace("RegisterAuthor(\"current\",", "RegisterAuthor(43,", StringComparison.Ordinal)
            .Replace("Result _result = null!;", "Result _result = null!; static readonly double Overflow = 1e100;", StringComparison.Ordinal)
            .Replace("ForEventSource(\"other\")", $"ForEventSource({expression})", StringComparison.Ordinal)
            .Replace("_otherId = EventSourceId.New();", $"_otherId = {initializer};", StringComparison.Ordinal);
        return SourceConversionDocument.GenerateFor(ScenarioSources(slice, scenario));
    }

    sealed class SourceConversionDocument : a_generated_document
    {
        public static SourceConversionDocument GenerateFor((string Path, string Text)[] sources)
        {
            var document = new SourceConversionDocument();
            document.Generate(sources);
            return document;
        }

        public void AssertStatedSource(object expected)
        {
            Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Given.Single().For!.Value.ShouldEqual(expected);
            AssertDocument();
        }

        public void AssertSourceWithheld()
        {
            Result.Model.Slices.SelectMany(slice => slice.Specifications)
                .Select(specification => specification.Given.Single().For?.Value).ShouldBeEmpty();
            Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Severity == ScreenplayDiagnosticSeverity.Warning);
            AssertDocument();
        }

        public void AssertNotDisclosed(string value)
        {
            Result.Diagnostics.Any(diagnostic => diagnostic.Message.Contains(value, StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
            Result.Source.Contains(value, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        }
    }

    void AssertStatedSource(object expected)
    {
        Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Given.Single().For!.Value.ShouldEqual(expected);
        AssertDocument();
    }
}
