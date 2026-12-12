// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator;

public class when_recovering_stage_requirements : a_generated_document
{
    [Theory]
    [InlineData("Window", "To", SemanticComparisonOperator.GreaterThanOrEqual, "From", "Window must not be inverted.")]
    [InlineData("Approve", "ApprovedBy", SemanticComparisonOperator.NotEqual, "RequestedBy", "Approver must differ from requester.")]
    [InlineData("Match", "Raw", SemanticComparisonOperator.Equal, "Member", "The values must match.")]
    [InlineData("Golden", "To", SemanticComparisonOperator.GreaterThanOrEqual, "From", null)]
    void should_bind_the_command_requirement_in_executable_mode(string source, string left, SemanticComparisonOperator operation, string right, string? message)
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = false }, StageRequirementSources.For(source));

        AssertDocument();
        var command = Command();
        var requirement = command.Requirements.Single();
        var first = command.Properties.Single(property => string.Equals(property.Name, left, StringComparison.OrdinalIgnoreCase));
        var second = command.Properties.Single(property => string.Equals(property.Name, right, StringComparison.OrdinalIgnoreCase));
        requirement.Condition.ShouldEqual(new SemanticComparison(new(first.Id, null), operation, new(second.Id, null)));
        requirement.Message.ShouldEqual(message);
        requirement.Severity.ShouldEqual(SemanticValidationSeverity.Error);
        if (source != "Golden")
        {
            Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule);
        }
    }

    [Theory]
    [InlineData("Window", false)]
    [InlineData("Match", true)]
    void should_leave_the_requirement_in_code_below_its_comparison_version(string source, bool uuid)
    {
        Generate(new ScreenplayOptions { MaximumExecutableModelVersion = uuid ? SemanticVersion.V27 : SemanticVersion.V25 }, StageRequirementSources.For(source));

        AssertPartialDocument();
        Command().Requirements.ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule);
    }

    [Theory]
    [InlineData("Window", "ValidationResultSeverity.Error", "ValidationResultSeverity.Warning")]
    [InlineData("Window", "[BlockOnValidationSeverity(ValidationResultSeverity.Error)]", "")]
    [InlineData("Window", ": CommandValidator<KeepWindow>", ": AbstractValidator<KeepWindow>")]
    [InlineData("Window", "    public KeepWindowValidator()", "    public KeepWindowValidator(bool enabled)")]
    [InlineData("Window", "    RuleFor(_ => _)", "    if (DateTimeOffset.Now.Hour == 0) RuleFor(_ => _)")]
    [InlineData("Window", "RuleFor(_ => _)", "RuleFor(_ => _ ?? null!)")]
    [InlineData("Window", " >= 0", " >= 1")]
    [InlineData("Window", "command.To.Value.CompareTo(command.From.Value)", "command.To.Value.CompareTo(command.From)")]
    [InlineData("Window", "command.From.Value) >= 0)", "command.From.Value) >= 0 && command.Id != string.Empty)")]
    [InlineData("Window", "WithMessage(\"Window must not be inverted.\")", "WithMessage(\"Window must not be inverted.\").When(command => command.Id != string.Empty)")]
    [InlineData("Window", "WithMessage(\"Window must not be inverted.\")", "WithMessage(command => command.Id)")]
    [InlineData("Window", "WithMessage(\"Window must not be inverted.\")", "WithMessage(\"Window must not be inverted.\").WithSeverity(FluentValidation.Severity.Warning)")]
    [InlineData("Match", "object.Equals(command.Raw, command.Member.Value)", "command.Raw.Equals(command.Member.Value)")]
    [InlineData("Match", "object.Equals(command.Raw, command.Member.Value)", "EqualityComparer<Guid>.Default.Equals(command.Raw, command.Member.Value)")]
    [InlineData("Match", "object.Equals(command.Raw, command.Member.Value)", "object.Equals(command.Raw, Guid.Empty)")]
    [InlineData("Match", "Guid Raw)", "Guid? Raw)")]
    [InlineData("Match", "    /// <inheritdoc/>", "    public Guid Raw { get; set; } = Raw;\n\n    /// <inheritdoc/>")]
    void should_leave_nonmatching_rules_in_code(string source, string original, string replacement)
    {
        Generate(StageRequirementSources.For(source, text => text.Replace(original, replacement, StringComparison.Ordinal)));

        AssertPartialDocument();
        Command().Requirements.ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule);
    }

    static IEnumerable<SemanticCommand> CommandsIn(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Commands).Concat(feature.Features.SelectMany(CommandsIn));

    SemanticCommand Command() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features).SelectMany(CommandsIn).Single();
}
