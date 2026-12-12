// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_stage_rendered_date_validations : a_generated_document
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_a_concept_instant_rule_with_its_explicit_message(bool authoring)
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = authoring }, StageDateValidationSources.For("CompareInstant"));
        AssertInstantRule("at", SemanticValidationRuleKind.Equal, "The instant must match.");
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldEqual(0);
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldEqual(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_an_instant_rule_and_the_whole_command_requirement_without_their_default_messages(bool authoring)
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = authoring }, StageDateValidationSources.For("KeepWindow"));
        AssertInstantRule("to", SemanticValidationRuleKind.GreaterThanOrEqual, null);
        Assert.Single(Command().Requirements).Message.ShouldBeNull();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldEqual(0);
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldEqual(0);
    }

    [Fact]
    public void should_preserve_individual_ticks_and_a_message_that_is_not_the_default_for_the_operator()
    {
        Generate(StageDateValidationSources.For("KeepWindow", source => source
            .Replace("639028224000000000L, TimeSpan.Zero)) >= 0", "639028224000000001L, TimeSpan.Zero)) > 0", StringComparison.Ordinal)
            .Replace("00.0000000Z", "00.0000001Z", StringComparison.Ordinal)));
        AssertDocument();
        var rule = Assert.Single(Command().Validations);
        rule.Kind.ShouldEqual(SemanticValidationRuleKind.GreaterThan);
        rule.Operand.ShouldEqual(new SemanticTextValue("2026-01-01T00:00:00.0000001Z"));
        rule.Message.ShouldEqual("A value must be at least '2026-01-01T00:00:00.0000001Z'.");
    }

    [Fact]
    public void should_leave_the_rule_in_code_below_v26()
    {
        Generate(new ScreenplayOptions { MaximumExecutableModelVersion = SemanticVersion.V25 }, StageDateValidationSources.For("CompareInstant"));
        AssertDocument();
        Command().Validations.ShouldBeEmpty();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldEqual(1);
    }

    [Theory]
    [InlineData("TimeSpan.Zero)) == 0", "TimeSpan.Zero)) == 1")]
    [InlineData("TimeSpan.Zero", "TimeSpan.FromHours(1)")]
    [InlineData("639028224000000000L", "long.MaxValue")]
    [InlineData("639028224000000000L", "3155378976000000000L")]
    [InlineData("value.CompareTo(", "DateTimeOffset.UnixEpoch.CompareTo(")]
    [InlineData("    /// <inheritdoc/>", "    public Instant At { get; set; } = At;\n\n    /// <inheritdoc/>")]
    [InlineData("WithMessage(\"The instant must match.\");", "WithMessage(\"The instant must match.\").When(command => command.Id.Length > 0);")]
    public void should_leave_unproven_rules_in_code(string original, string replacement)
    {
        Generate(StageDateValidationSources.For("CompareInstant", source => source.Replace(original, replacement, StringComparison.Ordinal)));
        AssertDocument();
        Command().Validations.ShouldBeEmpty();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldEqual(2);
    }

    [Fact]
    public void should_leave_a_rule_using_a_non_framework_zero_in_code()
    {
        Generate(StageDateValidationSources.For("CompareInstant", source => source.Replace("TimeSpan.Zero", "Offset.Zero", StringComparison.Ordinal) +
            "\npublic static class Offset { public static readonly TimeSpan Zero = TimeSpan.FromHours(1); }"));
        AssertDocument();
        Command().Validations.ShouldBeEmpty();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldEqual(2);
    }

    void AssertInstantRule(string property, SemanticValidationRuleKind kind, string? message)
    {
        AssertDocument();
        var command = Command();
        var rule = Assert.Single(command.Validations);
        rule.Property.ShouldEqual(command.Properties.Single(input => string.Equals(input.Name, property, StringComparison.OrdinalIgnoreCase)).Id);
        rule.Kind.ShouldEqual(kind);
        rule.Operand.ShouldEqual(new SemanticTextValue("2026-01-01T00:00:00.0000000Z"));
        rule.Message.ShouldEqual(message);
        Bound.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V26);
    }

    SemanticCommand Command() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(Commands).Single();

    static IEnumerable<SemanticCommand> Commands(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Commands).Concat(feature.Features.SelectMany(Commands));
}
