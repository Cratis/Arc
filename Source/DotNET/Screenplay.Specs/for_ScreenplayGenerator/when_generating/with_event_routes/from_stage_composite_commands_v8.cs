// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Screenplay.Semantics;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_composite_commands_v8 : a_generated_document
{
    static readonly ScreenplayOptions _options = new() { Domain = "M", Module = "M", SegmentsToSkip = 1 };

    [Fact]
    public void should_recover_book_with_its_declared_parts_and_shared_destination()
    {
        Generate(_options, StageEventRoutesV8.CompositeSources);
        AssertDocument();
        var account = Bound.Value!.Model.Application.EventSources.Single(source => source.Name == "Account");
        var command = Assert.Single(Books());
        var route = command.Route!;
        route.Source.ShouldEqual(account.Id);
        route.Stream.ShouldEqual(account.Streams.Single(stream => stream.Name == "Ledger").Id);
        route.StreamIdParts.Select(part => part.Part).ShouldEqual(["project", "period"]);
        route.StreamIdParts.Select(part => Target(part.Value)).ShouldEqual([
            command.Properties.Single(property => property.Name == "project").Id,
            command.Properties.Single(property => property.Name == "period").Id]);
        var id = command.Properties.Single(property => property.Name == "id");
        id.IsIdentifier.ShouldBeTrue();
        command.Destination!.Type.ShouldEqual(id.Type);
        Target(command.Destination.Value).ShouldEqual(id.Id);
        var production = command.Produces.Single();
        production.Route.ShouldBeNull();
        Target(production.Destination).ShouldEqual(id.Id);
    }

    [Theory]
    [InlineData("StreamIds.Uuid(Project), streamIdPart1", "streamIdPart1, StreamIds.Uuid(Project)")]
    [InlineData("Period.Length == 0", "Period.Length == 1")]
    [InlineData("if (!StreamIds.TryText", "_ = Period.Trim(); if (!StreamIds.TryText")]
    [InlineData("part.Replace(\"%\", \"%25\"", "part.Replace(\"%\", \"%20\"")]
    public void should_keep_the_existing_refusal_when_the_checked_composite_does_not_match(string original, string modified)
    {
        Generate(_options, [.. StageEventRoutesV8.CompositeSources.Select(source => (source.Path, source.Text.Replace(original, modified, StringComparison.Ordinal)))]);
        ShouldWithholdUnprovenRouting();
    }

    [Fact]
    public void should_not_recover_the_route_without_its_identity_metadata()
    {
        Generate(_options, [.. StageEventRoutesV8.CompositeSources.Where(source => !source.Text.Contains("AssemblyMetadataAttribute", StringComparison.Ordinal))]);
        ShouldWithholdUnprovenRouting();
    }

    void ShouldWithholdUnprovenRouting()
    {
        AssertPartialDocument();
        var command = Assert.Single(Books());
        command.Route.ShouldBeNull();
        command.Destination.ShouldBeNull();
        command.Properties.Any(property => property.IsIdentifier).ShouldBeFalse();
        command.Produces.Single().Destination.ShouldBeNull();
        Result.Diagnostics.Select(diagnostic => diagnostic.Code).ShouldEqual([
            ScreenplayDiagnosticCodes.UnreadableCommandRoute,
            ScreenplayDiagnosticCodes.UnrepresentableProductionDestination,
            ScreenplayDiagnosticCodes.EventSourceNotRepresentable]);
    }

    static SemanticId Target(SemanticExpression? expression) => Assert.IsType<SemanticResolvedExpression>(expression).Target;

    IEnumerable<SemanticCommand> Books() => Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features)
        .SelectMany(feature => feature.Slices).SelectMany(slice => slice.Commands).Where(command => command.Name == "Book");
}
