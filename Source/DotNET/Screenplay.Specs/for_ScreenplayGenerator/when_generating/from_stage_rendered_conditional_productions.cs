// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class from_stage_rendered_conditional_productions : a_generated_document
{
    [Theory]
    [InlineData("KeepDate", "DateKept", "Day", ComparisonKind.GreaterThan, "2026-01-01", true, "when day > \"2026-01-01\"")]
    [InlineData("KeepWindow", "WindowDated", "Date", ComparisonKind.GreaterThanOrEqual, "2026-01-01", true, "when date >= \"2026-01-01\"")]
    [InlineData("FlagMember", "MemberFlagged", "Member", ComparisonKind.Equal, "a1111111-1111-4111-8111-111111111111", true, "when member == \"a1111111-1111-4111-8111-111111111111\"")]
    [InlineData("Update", "Noted", "ApprovedBy", ComparisonKind.NotEqual, "RequestedBy", false, "when approvedBy != requestedBy")]
    public void should_recover_the_guard_in_both_modes(string command, string produced, string left, ComparisonKind comparison, string right, bool literal, string expected)
    {
        var isUpdate = string.Equals(command, "Update", StringComparison.Ordinal);
        foreach (var authoring in new[] { false, true })
        {
            Generate(new ScreenplayOptions { AuthoringOnlyConstructs = authoring }, StageConditionalProductionSources.For(command));
            Production(command, produced).When.ShouldEqual(new ComparisonCondition(left, comparison, literal ? new LiteralSource(right) : new PropertyPathSource(right)));
            Result.Source.ShouldContain(expected);
            if (isUpdate)
            {
                AssertPartialDocument();
            }
            else
            {
                AssertDocument();
            }

            Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldEqual(0);
            Bound.Value!.Model.SemanticVersion.ShouldEqual(authoring && isUpdate ? SemanticVersion.V79 : (isUpdate || string.Equals(command, "FlagMember", StringComparison.Ordinal)) ? SemanticVersion.V28 : SemanticVersion.V26);
        }
    }

    [Theory]
    [InlineData("KeepDate", 1)]
    [InlineData("KeepWindow", 2)]
    [InlineData("FlagMember", 1)]
    [InlineData("Update", 2)]
    public void should_recover_the_shared_command_destination(string name, int productionCount)
    {
        var sources = StageConditionalProductionSources.For(name);
        if (name == "Update")
        {
            sources = [.. sources, ("Library/ReadProtection.AssemblyInfo.g.cs", "[assembly: Cratis.Arc.Commands.ReadProtection(Cratis.Arc.Commands.ReadProtectionMode.On)]")];
        }
        Generate(sources);
        AssertDocument();
        var command = Command();
        var identifier = command.Properties.Single(property => property.Name == "id");
        identifier.IsIdentifier.ShouldBeTrue();
        command.Destination.ShouldNotBeNull();
        command.Produces.Length.ShouldEqual(productionCount);
        foreach (var production in command.Produces)
        {
            Assert.IsType<SemanticResolvedExpression>(production.Destination).Target.ShouldEqual(identifier.Id);
        }
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnrepresentableProductionDestination).ShouldBeFalse();
    }

    [Theory]
    [InlineData("new List<EventForEventSourceId>()", "new List<EventForEventSourceId>(1)")]
    [InlineData("new EventForEventSourceId(Id, new WindowDated())", "new EventForEventSourceId(\"other\", new WindowDated())")]
    [InlineData("var stageProduces0 = true;", "System.Console.WriteLine(Id); var stageProduces0 = true;")]
    [InlineData("return stageEvents;", "return System.Linq.Enumerable.ToArray(stageEvents);")]
    public void should_withhold_the_destination_when_the_list_is_not_proven(string original, string replacement)
    {
        Generate(StageConditionalProductionSources.For("KeepWindow", source => source.Replace(original, replacement, StringComparison.Ordinal)));
        AssertPartialDocument();
        var command = Command();
        command.Properties.Any(property => property.IsIdentifier).ShouldBeFalse();
        command.Destination.ShouldBeNull();
        command.Produces.Length.ShouldEqual(2);
        command.Produces.All(production => production.Destination is null).ShouldBeTrue();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnrepresentableProductionDestination).ShouldBeTrue();
    }

    [Theory]
    [InlineData("KeepWindow", "WindowKept")]
    [InlineData("Update", "Recorded")]
    public void should_keep_the_first_production_unconditional_without_relying_on_local_names(string command, string produced)
    {
        Generate(StageConditionalProductionSources.For(command, source => source
            .Replace("stageProduces", "selected", StringComparison.Ordinal)
            .Replace("stageEvents", "events", StringComparison.Ordinal)));
        Production(command, produced).When.ShouldBeNull();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldEqual(0);
    }

    [Theory]
    [InlineData("stageProduces0 = true", "stageProduces0 = false")]
    [InlineData("if (stageProduces0)", "stageProduces0 = false;\n        if (stageProduces0)")]
    [InlineData("if (stageProduces0)", "if (!stageProduces0)")]
    [InlineData("return stageEvents;", "return System.Linq.Enumerable.ToArray(stageEvents);")]
    [InlineData("new List<EventForEventSourceId>()", "new List<EventForEventSourceId>(1)")]
    public void should_keep_reporting_a_branch_outside_the_proven_unconditional_append_shape(string original, string replacement)
    {
        Generate(StageConditionalProductionSources.For("KeepWindow", source => source.Replace(original, replacement, StringComparison.Ordinal)));
        AssertDocument();
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldEqual(1);
    }

    [Theory]
    [InlineData("Day.CompareTo(new DateOnly(2026, 1, 1)) > 0", "Day.CompareTo(new DateOnly(2026, 1, 1)) < 0")]
    [InlineData("Day.CompareTo(new DateOnly(2026, 1, 1)) > 0", "new DateOnly(2026, 1, 1).CompareTo(Day) > 0")]
    public void should_preserve_date_ordering(string original, string replacement)
    {
        Generate(StageConditionalProductionSources.For("KeepDate", source => source.Replace(original, replacement, StringComparison.Ordinal)));
        Production("KeepDate", "DateKept").When.ShouldEqual(new ComparisonCondition("Day", ComparisonKind.LessThan, new LiteralSource("2026-01-01")));
        AssertDocument();
    }

    [Fact]
    public void should_admit_a_uuid_literal_on_the_left()
    {
        const string Literal = "Guid.Parse(\"a1111111-1111-4111-8111-111111111111\")";
        Generate(StageConditionalProductionSources.For("FlagMember", source => source.Replace($"Member.Value, {Literal}", $"{Literal}, Member.Value", StringComparison.Ordinal)));
        Production("FlagMember", "MemberFlagged").When.ShouldEqual(new ComparisonCondition("Member", ComparisonKind.Equal, new LiteralSource("a1111111-1111-4111-8111-111111111111")));
        AssertDocument();
    }

    [Theory]
    [InlineData("KeepDate", "DateKept", false)]
    [InlineData("FlagMember", "MemberFlagged", true)]
    public void should_not_admit_the_guard_below_its_version(string command, string produced, bool uuid)
    {
        foreach (var authoring in new[] { false, true })
        {
            Generate(new ScreenplayOptions { MaximumExecutableModelVersion = uuid ? SemanticVersion.V27 : SemanticVersion.V25, AuthoringOnlyConstructs = authoring }, StageConditionalProductionSources.For(command));
            Result.Model.Slices.SelectMany(slice => slice.Commands).Single(candidate => candidate.Name == command).Produces
                .Any(production => production.EventName == produced && production.When is not null).ShouldBeFalse();
            Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule).ShouldBeTrue();
            AssertPartialDocument();
        }
    }

    [Theory]
    [InlineData("KeepDate", "DateKept", "    /// <inheritdoc/>", "    public DateOnly Day { get; set; } = Day;\n\n    /// <inheritdoc/>")]
    [InlineData("FlagMember", "MemberFlagged", "    /// <inheritdoc/>", "    public MemberId Member { get; set; } = Member;\n\n    /// <inheritdoc/>")]
    [InlineData("KeepDate", "DateKept", " > 0", " > 1")]
    [InlineData("KeepDate", "DateKept", "Day.CompareTo(new DateOnly(2026, 1, 1))", "Id.CompareTo(\"other\")")]
    [InlineData("KeepDate", "DateKept", "if (stageProduces0)", "stageProduces0 = false;\n        if (stageProduces0)")]
    [InlineData("FlagMember", "MemberFlagged", "if (stageProduces0)", "ref var guard = ref stageProduces0;\n        guard = false;\n        if (stageProduces0)")]
    [InlineData("FlagMember", "MemberFlagged", "Member.Value, Guid.Parse(\"a1111111-1111-4111-8111-111111111111\")", "Member.Value, Id")]
    [InlineData("Update", "Noted", "ApprovedBy.Value, RequestedBy.Value", "ApprovedBy.Value, Plant.Value")]
    public void should_leave_unproven_guards_in_code(string command, string produced, string original, string replacement)
    {
        Generate(StageConditionalProductionSources.For(command, source => source.Replace(original, replacement, StringComparison.Ordinal)));
        Production(command, produced).When.ShouldBeNull();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldBeTrue();
        AssertPartialDocument();
    }

    [Fact]
    public void should_not_unwrap_a_non_guid_concept()
    {
        Generate(StageConditionalProductionSources.For("FlagMember", source => source.Replace("MemberId Member", "TextMember Member", StringComparison.Ordinal) + """

            public record TextMember(string Text) : ConceptAs<string>(Text)
            {
                public new Guid Value { get; }
            }
            """));
        Production("FlagMember", "MemberFlagged").When.ShouldBeNull();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableCommandProduction).ShouldBeTrue();
        AssertPartialDocument();
    }

    static IEnumerable<SemanticCommand> Commands(SemanticFeature feature) =>
        feature.Slices.SelectMany(slice => slice.Commands).Concat(feature.Features.SelectMany(Commands));

    SemanticCommand Command() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features).SelectMany(Commands).Single();

    ProducesModel Production(string command, string produced) => Result.Model.Slices.SelectMany(slice => slice.Commands).Single(candidate => candidate.Name == command)
        .Produces.Single(production => production.EventName == produced);
}
