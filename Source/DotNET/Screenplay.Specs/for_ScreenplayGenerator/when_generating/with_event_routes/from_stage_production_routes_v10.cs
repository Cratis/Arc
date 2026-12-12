// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_production_routes_v10 : a_generated_document
{
    static readonly ScreenplayOptions _options = new() { Domain = "M", Module = "M", SegmentsToSkip = 1 };

    [Fact]
    public void should_recover_the_ordered_production_overrides_and_command_default()
    {
        Generate(_options, StageProductionRoutesV10.Sources);
        AssertDocument();
        var application = Bound.Value!.Model.Application;
        var account = application.EventSources.Single(source => source.Name == "Account");
        var book = Command("Book");
        book.Route!.Source.ShouldEqual(account.Id);
        book.Route.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Base").Id);
        Target(book.Route.StreamId).ShouldEqual(book.Properties.Single(property => property.Name == "period").Id);
        book.Produces.Length.ShouldEqual(3);
        var notes = book.Produces[0].Route!;
        notes.Source.ShouldEqual(account.Id);
        notes.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Notes").Id);
        Target(notes.StreamId).ShouldEqual(book.Properties.Single(property => property.Name == "period").Id);
        var periods = book.Produces[1].Route!;
        periods.Source.ShouldEqual(account.Id);
        periods.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Periods").Id);
        periods.StreamIdParts.Select(part => part.Part).ShouldEqual(["project", "month"]);
        periods.StreamIdParts.Select(part => Target(part.Value)).ShouldEqual([
            book.Properties.Single(property => property.Name == "project").Id,
            book.Properties.Single(property => property.Name == "period").Id]);
        book.Produces[2].Route.ShouldBeNull();
        ShouldUseIdentity(book);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_recover_the_conditional_override_without_routing_the_unconditional_production_to_it(bool specificEmptyTextFailure)
    {
        var sources = specificEmptyTextFailure
            ? WithChange("Error(\"Stream id property 'Bad'", "Error(Bad.Length == 0 ? \"A stream id text literal cannot be empty.\" : \"Stream id property 'Bad'")
            : StageProductionRoutesV10.Sources;
        Generate(_options, sources);
        AssertDocument();
        var account = Bound.Value!.Model.Application.EventSources.Single(source => source.Name == "Account");
        var skip = Command("Skip");
        skip.Route!.Source.ShouldEqual(account.Id);
        skip.Route.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Archive").Id);
        skip.Route.StreamId.ShouldBeNull();
        skip.Produces.Length.ShouldEqual(2);
        skip.Produces[0].Route.ShouldBeNull();
        skip.Produces[0].When.ShouldBeNull();
        var noted = skip.Produces[1];
        var condition = Assert.IsType<SemanticComparison>(noted.When);
        condition.Left.Property.ShouldEqual(skip.Properties.Single(property => property.Name == "enabled").Id);
        condition.Operator.ShouldEqual(SemanticComparisonOperator.Equal);
        Assert.IsType<SemanticBooleanValue>(condition.Right.Value).Value.ShouldBeTrue();
        noted.Route!.Source.ShouldEqual(account.Id);
        noted.Route.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Notes").Id);
        Target(noted.Route.StreamId).ShouldEqual(skip.Properties.Single(property => property.Name == "bad").Id);
        ShouldUseIdentity(skip);
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableCommandRoute || diagnostic.Code == ScreenplayDiagnosticCodes.UnrepresentableProductionDestination).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Book", "part.Replace(\"%\", \"%25\"", "part.Replace(\"%\", \"%20\"")]
    [InlineData("Skip", "return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(stageEvents);", "stageEvents.Clear(); return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(stageEvents);")]
    [InlineData("Skip", "StreamIds.TryText(Bad, out var production1StreamIdPart0)", "StreamIds.TryText(Bad.Trim(), out var production1StreamIdPart0)")]
    [InlineData("Book", "EventStreamId = streamIdPart0", "EventStreamId = production0StreamIdPart0")]
    [InlineData("Skip", "stageEvents.Add(new EventForEventSourceId(Id, new Noted())", "stageEvents.Add(new EventForEventSourceId(Bad, new Noted())")]
    public void should_not_infer_a_route_from_a_modified_render(string command, string original, string modified)
    {
        Generate(_options, WithChange(original, modified));
        AssertPartialDocument();
        var recovered = Command(command);
        recovered.Route.ShouldBeNull();
        recovered.Produces.Select(production => production.Route).OfType<SemanticCommandRoute>().ShouldBeEmpty();
        Result.Diagnostics.Any(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableCommandRoute).ShouldBeTrue();
    }

    static (string Path, string Text)[] WithChange(string original, string modified) =>
        StageProductionRoutesV10.Sources.Select(source => (source.Path, source.Text.Replace(original, modified, StringComparison.Ordinal))).ToArray();

    static SemanticId Target(SemanticExpression? expression) => Assert.IsType<SemanticResolvedExpression>(expression).Target;

    static void ShouldUseIdentity(SemanticCommand command)
    {
        var id = command.Properties.Single(property => property.Name == "id");
        id.IsIdentifier.ShouldBeTrue();
        command.Produces.Select(production => Target(production.Destination)).ShouldEqual(command.Produces.Select(_ => id.Id));
    }

    SemanticCommand Command(string name) => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Single(command => command.Name == name);
}
