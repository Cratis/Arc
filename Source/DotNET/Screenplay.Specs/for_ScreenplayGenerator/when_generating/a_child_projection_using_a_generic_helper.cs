// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Syntax;
using Cratis.Screenplay.Syntax.Projections;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class a_child_projection_using_a_generic_helper : a_generated_document
{
    const string Source = """
        using System;
        using System.Collections.Generic;
        using Cratis.Arc.Queries.ModelBound;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Projections;

        namespace Library.Engagements.Listing;

        [EventType] public record EngagementActivated(string Name);
        [EventType] public record EngagementExtended(DateTimeOffset NewEndDate);
        public enum TimelineEntryKind { Activated, Extended }

        public record TimelineEntry
        {
            public long SequenceNumber { get; init; }
            public TimelineEntryKind Kind { get; init; }
            public DateTimeOffset Occurred { get; init; }
            public string Actor { get; init; } = string.Empty;
            public DateTimeOffset? RelatedDate { get; init; }
        }

        [ReadModel]
        public record EngagementTimeline
        {
            public Guid Id { get; init; }
            public IEnumerable<TimelineEntry> Entries { get; init; } = [];
        }

        public partial class EngagementTimelineProjection : IProjectionFor<EngagementTimeline>
        {
            public void Define(IProjectionBuilderFor<EngagementTimeline> builder) => builder
                .Children(model => model.Entries, children => children
                    .IdentifiedBy(entry => entry.SequenceNumber)
                    .From<EngagementActivated>(from => Entry(from, TimelineEntryKind.Activated))
                    .From<EngagementExtended>(from => Entry(from, TimelineEntryKind.Extended)
                        .Set(entry => entry.RelatedDate).To(@event => @event.NewEndDate)));
        }
        """;

    const string Helper = """
        using Cratis.Chronicle.Projections;

        namespace Library.Engagements.Listing;

        public partial class EngagementTimelineProjection
        {
            static IFromBuilder<TimelineEntry, TEvent> Entry<TEvent>(IFromBuilder<TimelineEntry, TEvent> from, TimelineEntryKind kind) => from
                .UsingKeyFromContext(context => context.SequenceNumber)
                .Set(entry => entry.Kind).ToValue(kind)
                .Set(entry => entry.SequenceNumber).ToEventContextProperty(context => context.SequenceNumber)
                .Set(entry => entry.Occurred).ToEventContextProperty(context => context.Occurred)
                .Set(entry => entry.Actor).ToEventContextProperty(context => context.CausedBy.Subject);
        }
        """;

    void Because() => Generate((Analyzed.SlicePath, Source), ("Library/Feature/Slice/TimelineEntryMappings.cs", Helper));

    [Fact] void should_compile_the_document() => Result.Verification!.Errors.ShouldBeEmpty();

    [Theory]
    [InlineData("EngagementActivated", "activated", null)]
    [InlineData("EngagementExtended", "extended", "newEndDate")]
    void should_emit_the_complete_mapping_for_each_event(string eventName, string kind, string? relatedDate)
    {
        var children = Projections().Single().Blocks.OfType<ChildrenSyntax>().Single();
        var from = children.Blocks.OfType<FromSyntax>().Single(block => block.Events.Single().Event == eventName);
        var mappings = from.Mappings.OfType<SetMappingSyntax>().ToDictionary(mapping => mapping.Property, mapping => mapping.Source);

        ((EventContextExpressionSyntax)((ExpressionKeySyntax)from.Key!).Expression).Path.ShouldEqual("sequenceNumber");
        ((LiteralExpressionSyntax)mappings["kind"]).Value.ShouldEqual(kind);
        ((EventContextExpressionSyntax)mappings["sequenceNumber"]).Path.ShouldEqual("sequenceNumber");
        ((EventContextExpressionSyntax)mappings["actor"]).Path.ShouldEqual("causedBy.subject");
        ((EventContextExpressionSyntax)mappings["occurred"]).Path.ShouldEqual("occurred");
        (mappings.GetValueOrDefault("relatedDate") as PathExpressionSyntax)?.Path.ShouldEqual(relatedDate);
    }

    [Theory]
    [InlineData("", "from", "TimelineEntryKind.Activated")]
    [InlineData("static ", "Entry(from, kind)", "TimelineEntryKind.Activated")]
    [InlineData("static ", "from.Set(entry => entry.Kind).ToValue(kind)", "new TimelineEntry().Kind")]
    void should_omit_the_projection_and_report_an_unreadable_helper(string modifier, string body, string argument)
    {
        var helper = $$"""
            using Cratis.Chronicle.Projections;
            namespace Library.Engagements.Listing;
            public partial class EngagementTimelineProjection
            {
                {{modifier}}IFromBuilder<TimelineEntry, TEvent> Entry<TEvent>(IFromBuilder<TimelineEntry, TEvent> from, TimelineEntryKind kind) => {{body}};
            }
            """;
        var source = Source.Replace("Entry(from, TimelineEntryKind.Activated)", $"Entry(from, {argument})", StringComparison.Ordinal);

        Generate((Analyzed.SlicePath, source), ("Library/Feature/Slice/TimelineEntryMappings.cs", helper));

        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldContain(ScreenplayDiagnosticCodes.UnmappableProjectionConstruct);
        Result.Verification!.Errors.ShouldBeEmpty();
        Projections().ShouldBeEmpty();
    }

    IEnumerable<ProjectionSyntax> Projections() => Result.Verification!.Application!.Modules
        .SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices)
        .SelectMany(slice => slice.Projections);
}
