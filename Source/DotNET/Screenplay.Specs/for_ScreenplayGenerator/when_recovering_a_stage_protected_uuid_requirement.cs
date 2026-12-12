// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator;

public class when_recovering_a_stage_protected_uuid_requirement : a_generated_document
{
    const string Member = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    const string DefaultMessage = "Command requirement was not met.";
    const string Source = $$"""
        using System;
        using System.Collections.Generic;
        using Cratis.Arc.Commands;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Arc.Validation;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.EventSequences;
        using Cratis.Chronicle.Projections;
        using Cratis.Chronicle.ReadModels;
        using Cratis.Concepts;
        using OneOf;

        [assembly: ReadProtection(ReadProtectionMode.On)]

        namespace Library.M.F;

        public static class Comparer
        {
            public static bool Equals(object left, object right) => false;
        }
        public record MemberId(Guid Value) : ConceptAs<Guid>(Value);
        [EventType] public record Recorded(MemberId MemberId);
        [EventType] public record Removed();
        [EventType] public record Noted();
        [ReadModel]
        public record View(MemberId MemberId, string Id)
        {
            public static View? Get(IReadModels readModels, EventSourceId id) => null;
        }
        public class Build : IProjectionFor<View>
        {
            public void Define(IProjectionBuilderFor<View> builder) => builder
                .From<Recorded>(from => from.Set(model => model.MemberId).To(evt => evt.MemberId))
                .RemovedWith<Removed>();
        }

        [Command]
        public record Update(MemberId RequestedBy, Guid Raw, Guid Other, string Id, MemberId ApprovedBy) : ICanProvideEventSourceId
        {
            public EventSourceId GetEventSourceId() => Id;
            public OneOf<IEnumerable<EventForEventSourceId>, ValidationResult> Handle([LookUpBy(nameof(Update.Id))] View? view)
            {
                if (view is null) return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("View does not exist."));
                if (!(((object.Equals(RequestedBy.Value, Guid.Parse("{{Member}}"))) && (!object.Equals(view.MemberId.Value, RequestedBy.Value))) && (object.Equals(Raw, Other)))) return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("{{DefaultMessage}}"));
                var stageProduces0 = true;
                var stageProduces1 = (!object.Equals(ApprovedBy.Value, RequestedBy.Value));
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Recorded(RequestedBy)));
                }
                if (stageProduces1)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Noted()));
                }
                return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(stageEvents);
            }
        }
        """;

    [Theory]
    [InlineData(DefaultMessage, null)]
    [InlineData("The requester must differ from the member.", "The requester must differ from the member.")]
    void should_bind_the_protected_requirement_in_executable_mode(string message, string? boundMessage)
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = false }, (Analyzed.SlicePath, Source.Replace(DefaultMessage, message, StringComparison.Ordinal)));

        AssertDocument();
        Bound.Value!.Model.SemanticVersion.ShouldEqual(SemanticVersion.V28);
        var command = Command();
        var read = command.Reads.Single();
        var model = Slices().SelectMany(slice => slice.ReadModels).Single(item => item.Id == read.ReadModel);
        var memberId = model.Properties.Single(property => string.Equals(property.Name, "memberId", StringComparison.OrdinalIgnoreCase)).Id;
        var requester = Input(command, "requestedBy");
        var expected = new SemanticLogicalCondition(
            new SemanticLogicalCondition(
                new SemanticComparison(new(requester, null), SemanticComparisonOperator.Equal, new(default, SemanticValue.Text(Member))),
                SemanticLogicalOperator.And,
                new SemanticComparison(new(memberId, null) { Read = read.Name }, SemanticComparisonOperator.NotEqual, new(requester, null))),
            SemanticLogicalOperator.And,
            new SemanticComparison(new(Input(command, "raw"), null), SemanticComparisonOperator.Equal, new(Input(command, "other"), null)));

        command.Requirements.Single().ShouldEqual(new SemanticRequirement(expected, boundMessage));
    }

    [Fact]
    void should_leave_the_uuid_requirement_in_code_below_v28()
    {
        Generate(new ScreenplayOptions { MaximumExecutableModelVersion = SemanticVersion.V27 }, (Analyzed.SlicePath, Source));

        AssertPartialDocument();
        Command().Reads.Length.ShouldEqual(1);
        Command().Requirements.ShouldBeEmpty();
        Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnmappableValidationRule);
    }

    [Fact]
    void should_not_bind_the_requirement_if_the_read_is_not_protected()
    {
        Generate(new ScreenplayOptions { AuthoringOnlyConstructs = false }, (Analyzed.SlicePath, Source.Replace("ReadProtectionMode.On", "ReadProtectionMode.Off", StringComparison.Ordinal)));

        AssertPartialDocument();
        Command().Reads.ShouldBeEmpty();
        Command().Requirements.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("object.Equals(Raw, Other)", "Raw.Equals(Other)")]
    [InlineData("object.Equals(Raw, Other)", "Comparer.Equals(Raw, Other)")]
    [InlineData("object.Equals(Raw, Other)", "EqualityComparer<Guid>.Default.Equals(Raw, Other)")]
    [InlineData("object.Equals(Raw, Other)", "object.Equals((object)Raw, Other)")]
    [InlineData("object.Equals(Raw, Other)", "object.Equals(objA: Raw, objB: Other)")]
    [InlineData("object.Equals(Raw, Other)", "object.Equals(Raw, Guid.Empty)")]
    [InlineData("Guid.Parse(\"" + Member + "\")", "new Guid(\"" + Member + "\")")]
    [InlineData("Guid.Parse(\"" + Member + "\")", "Guid.Parse(input: \"" + Member + "\")")]
    [InlineData("Guid.Parse(\"" + Member + "\")", "Guid.Parse(\"\" + \"" + Member + "\")")]
    [InlineData("Guid Raw, Guid Other", "Guid? Raw, Guid Other")]
    [InlineData("public record MemberId(Guid Value) : ConceptAs<Guid>(Value);", "public record MemberId(Guid Value) : ConceptAs<Guid>(Value) { public new Guid Value => Guid.Empty; }")]
    [InlineData("public static View? Get", "public MemberId MemberId { get; set; } = MemberId; public static View? Get")]
    [InlineData("&& (object.Equals(Raw, Other))", "|| (object.Equals(Raw, Other))")]
    [InlineData("Error(\"" + DefaultMessage + "\")", "Error(\"" + DefaultMessage + "\", [nameof(Raw)])")]
    void should_leave_nonmatching_guards_in_code(string original, string replacement)
    {
        Generate((Analyzed.SlicePath, Source.Replace(original, replacement, StringComparison.Ordinal)));

        AssertPartialDocument();
        Command().Reads.Length.ShouldEqual(1);
        Command().Requirements.ShouldBeEmpty();
    }

    static SemanticId Input(SemanticCommand command, string name) =>
        command.Properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Id;

    static IEnumerable<SemanticSlice> SlicesIn(SemanticFeature feature) => feature.Slices.Concat(feature.Features.SelectMany(SlicesIn));

    IEnumerable<SemanticSlice> Slices() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features).SelectMany(SlicesIn);

    SemanticCommand Command() => Slices().SelectMany(slice => slice.Commands).Single();
}
