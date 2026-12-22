// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_an_append_with_a_concept_source : a_generated_document
{
    const string ScenarioPath = "Library/Feature/Slice/when_appending/and_it_succeeds.cs";
    const string StatedValue = "hidden-source";
    const string UuidText = "AAAAAAAABBBB7CCC8DDDEEEEEEEEEEEE";
    const string CanonicalUuid = "aaaaaaaa-bbbb-7ccc-8ddd-eeeeeeeeeeee";
    const string ForwardingConcept = """
        using Cratis.Concepts;
        using Cratis.Chronicle.Events;

        namespace Library.Authors.Registration;

        public record SourceId(string Input) : ConceptAs<string>(Input)
        {
            public static implicit operator EventSourceId(SourceId id) => new(id.Value);
        }
        """;
    const string UuidConcept = """
        using System;
        using Cratis.Concepts;
        using Cratis.Chronicle.Events;

        namespace Library.Authors.Registration;

        public record SourceId(Guid Input) : ConceptAs<Guid>(Input)
        {
            public SourceId(string value) : this(ForwardedValue) { }
            public static implicit operator EventSourceId(SourceId id) => new(id.Value.ToString());
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_a_changing_constructor_without_repeating_its_value(bool held)
    {
        var concept = ForwardingConcept.Replace("ConceptAs<string>(Input)", "ConceptAs<string>(Input.ToUpperInvariant())", StringComparison.Ordinal);
        GenerateConceptSource(concept, held, StatedValue);

        AssertRefusedWithoutRepeating(StatedValue);
    }

    [Theory]
    [InlineData("Guid.Parse(value)", false)]
    [InlineData("Guid.Parse(value)", true)]
    [InlineData("new Guid(value)", false)]
    public void should_state_canonical_uuid_when_the_constructor_parses_unchanged_text(string forwardedValue, bool held)
    {
        GenerateConceptSource(UuidConcept.Replace("ForwardedValue", forwardedValue, StringComparison.Ordinal), held, UuidText);

        Result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Given.Single().For!.Value.ShouldEqual(CanonicalUuid);
        AssertDocument();
    }

    [Fact]
    public void should_refuse_a_constructor_that_edits_the_text_before_parsing()
    {
        const string forwarded = "Guid.Parse(value.Replace(\"AAAA\", \"BBBB\", StringComparison.Ordinal))";
        GenerateConceptSource(UuidConcept.Replace("ForwardedValue", forwarded, StringComparison.Ordinal), false, UuidText);

        AssertRefusedWithoutRepeating(UuidText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_a_changing_conversion_from_text_without_repeating_its_value(bool held)
    {
        var concept = ForwardingConcept.Replace(
            "public static implicit operator EventSourceId", "public static implicit operator SourceId(string value) => new(value.ToUpperInvariant()); public static implicit operator EventSourceId", StringComparison.Ordinal);
        var scenario = Scenario(held, $"\"{StatedValue}\"").Replace(
            $"new SourceId(\"{StatedValue}\")", held ? $"\"{StatedValue}\"" : $"(SourceId)\"{StatedValue}\"", StringComparison.Ordinal);
        GenerateWithSource(concept, scenario);

        AssertRefusedWithoutRepeating(StatedValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_refuse_a_changing_conversion_to_text_without_repeating_its_value(bool held)
    {
        var concept = ForwardingConcept.Replace(
            "public static implicit operator EventSourceId", "public static explicit operator string(SourceId id) => id.Value.ToUpperInvariant(); public static implicit operator EventSourceId", StringComparison.Ordinal);
        var scenario = Scenario(held, $"\"{StatedValue}\"")
            .Replace("readonly SourceId _other", "readonly EventSourceId _other", StringComparison.Ordinal)
            .Replace("new SourceId(", "(string)new SourceId(", StringComparison.Ordinal);
        GenerateWithSource(concept, scenario);

        AssertRefusedWithoutRepeating(StatedValue);
    }

    [Fact]
    public void should_refuse_numeric_narrowing_inside_a_conversion()
    {
        var concept = ForwardingConcept.Replace("string", "short", StringComparison.Ordinal).Replace(
            "public static implicit operator EventSourceId(SourceId id) => new(id.Value);",
            "public static implicit operator SourceId(int value) => new((short)value); public static implicit operator EventSourceId(SourceId id) => id.Value.ToString();",
            StringComparison.Ordinal);
        var scenario = Scenario(held: false, "(short)1").Replace("new SourceId((short)1)", "(SourceId)65537", StringComparison.Ordinal);
        GenerateWithSource(concept, scenario);

        AssertRefusedWithoutRepeating("65537");
    }

    [Theory]
    [InlineData("string", "\"hidden-source\"", StatedValue)]
    [InlineData("int", "42", 42)]
    public void should_recover_a_source_when_its_constructor_and_conversion_are_in_another_analyzed_project(string backing, string argument, object expected)
    {
        const string contractsName = "Library.Contracts";
        var concept = ForwardingConcept.Replace("string", backing, StringComparison.Ordinal).Replace("new(id.Value)", "new(id.Value.ToString())", StringComparison.Ordinal);
        var contracts = Analyzed.Project(contractsName, [], ("Contracts/SourceId.cs", concept));
        var application = Analyzed.Project(
            "Library",
            [Analyzed.Package(contractsName, concept)],
            Analyzed.Root,
            (Analyzed.SlicePath, EventAppendSources.Producer),
            (ScenarioPath, Scenario(held: true, argument)),
            (IntegrationTesting.Path, IntegrationTesting.Source));
        Analyzed.ErrorsIn(application).ShouldBeEmpty();

        var result = new ScreenplayGenerator().Generate([application, contracts], new());

        result.Model.Slices.SelectMany(slice => slice.Specifications).Single().Given.Single().For!.Value.ShouldEqual(expected);
    }

    static string Scenario(bool held, string argument)
    {
        const string occurrence = "new EventSourceId(\"current\")";
        var creation = $"new SourceId({argument})";
        var scenario = EventAppendSources.With(held ? "_other" : creation, occurrence, occurrence);
        return held
            ? scenario.Replace("readonly EventSourceId _first = EventSourceId.New();", $"readonly SourceId _other = {creation};", StringComparison.Ordinal)
            : scenario;
    }

    void GenerateConceptSource(string concept, bool held, string value) => GenerateWithSource(concept, Scenario(held, $"\"{value}\""));

    void GenerateWithSource(string concept, string scenario)
    {
        (string Path, string Text)[] sources =
        [
            (Analyzed.SlicePath, EventAppendSources.Producer),
            (ScenarioPath, scenario),
            ("Library/Contracts/SourceId.cs", concept),
            (IntegrationTesting.Path, IntegrationTesting.Source)
        ];
        Analyzed.ErrorsIn(sources).ShouldBeEmpty();
        Generate(sources);
    }

    void AssertRefusedWithoutRepeating(string value)
    {
        AssertPartialDocument();
        Result.Model.Slices.SelectMany(slice => slice.Specifications).ShouldBeEmpty();
        var diagnostic = Result.Diagnostics.Single(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification);
        diagnostic.Message.ShouldContain("SourceId");
        diagnostic.Message.Contains(value, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
        Result.Source.Contains(value, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();
    }
}
