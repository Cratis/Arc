// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public partial class from_a_command_scenario_with_another_sources_given
{
    const string NumericSourceConcept = """

        public enum ExampleSource { Named = 42 }

        public record OtherSourceId(int Value) : Cratis.Concepts.ConceptAs<int>(Value)
        {
            public static implicit operator OtherSourceId(int value) => new(value);
            public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value.ToString());
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_state_the_value_actually_passed_to_the_operator(bool held)
    {
        const string expression = "(OtherSourceId)42.9";
        GenerateNumericSource(held ? "_otherId" : expression, held ? expression : "EventSourceId.New()");

        AssertStatedSource(42);
    }

    [Theory]
    [InlineData("checked((OtherSourceId)42.9m)", 42)]
    [InlineData("(OtherSourceId)(int)ExampleSource.Named", 42)]
    [InlineData("unchecked((OtherSourceId)4294967338L)", 42)]
    public void should_state_the_exact_scalar_after_a_deterministic_operand_conversion(string expression, int expected)
    {
        GenerateNumericSource(expression);

        AssertStatedSource(expected);
    }

    [Theory]
    [InlineData("unchecked((OtherSourceId)1e100)")]
    [InlineData("checked((OtherSourceId)Overflow)")]
    public void should_not_state_an_unprovable_numeric_operand(string expression)
    {
        GenerateNumericSource(expression);

        AssertSourceWithheld();
    }

    [Fact]
    public void should_not_invoke_a_method_group_to_read_a_conversion_operand()
    {
        const string conversion = """

            public record OtherSourceId(string Value) : Cratis.Concepts.ConceptAs<string>(Value)
            {
                public static implicit operator OtherSourceId(System.Func<string> value) => new(value());
                public static implicit operator EventSourceId(OtherSourceId value) => new(value.Value);
                public static string Read() => "hidden-source";
            }
            """;
        var scenario = Scenario.Replace("ForEventSource(\"other\")", "ForEventSource((OtherSourceId)OtherSourceId.Read)", StringComparison.Ordinal);
        GenerateScenario(Slice + conversion, scenario);

        AssertSourceWithheld();
    }

    void GenerateNumericSource(string expression, string initializer = "EventSourceId.New()")
    {
        var slice = Slice.Replace("[Key] string Id", "[Key] int Id", StringComparison.Ordinal) + NumericSourceConcept;
        var scenario = Scenario.Replace("RegisterAuthor(\"current\",", "RegisterAuthor(43,", StringComparison.Ordinal)
            .Replace("Result _result = null!;", "Result _result = null!; static readonly double Overflow = 1e100;", StringComparison.Ordinal)
            .Replace("ForEventSource(\"other\")", $"ForEventSource({expression})", StringComparison.Ordinal)
            .Replace("_otherId = EventSourceId.New();", $"_otherId = {initializer};", StringComparison.Ordinal);
        GenerateScenario(slice, scenario);
    }

    void AssertStatedSource(object expected)
    {
        Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Given.Single().For!.Value.ShouldEqual(expected);
        AssertDocument();
    }

    void AssertSourceWithheld()
    {
        Result.Model.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification && diagnostic.Severity == ScreenplayDiagnosticSeverity.Warning);
        AssertDocument();
    }
}
