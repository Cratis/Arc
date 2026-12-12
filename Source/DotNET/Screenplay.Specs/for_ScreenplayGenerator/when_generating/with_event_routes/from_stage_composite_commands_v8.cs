// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_composite_commands_v8 : a_generated_document
{
    void Because() => Generate(StageEventRoutesV8.CompositeSources);

    [Fact]
    public void should_read_the_attributed_command_stream_without_the_composite_mapping()
    {
        var command = Result.Model.Slices.Single(slice => slice.Name == "S").Commands.Single();
        command.Name.ShouldEqual("Book");
        var route = command.Authoring!.Route!;
        route.Identity.ShouldEqual(new RouteIdentity("Account", "Ledger", "Account", "Ledger"));
        route.StreamIdType.ShouldBeNull();
        route.StreamIdParts.ShouldBeEmpty();
        command.Produces.Single().Route.ShouldBeNull();
    }

    [Fact]
    public void should_withhold_book_rather_than_bind_it_without_its_stream_id()
    {
        AssertPartialDocument();
        Bound.Value!.Model.Application.Modules.SelectMany(module => module.Features).SelectMany(feature => feature.Slices)
            .SelectMany(slice => slice.Commands).Where(command => command.Name == "Book").ShouldBeEmpty();
    }

    [Fact]
    public void should_report_both_route_losses() =>
        Result.Diagnostics.Select(diagnostic => diagnostic.Code)
            .Where(code => code == ScreenplayDiagnosticCodes.EventSourceNotRepresentable || code == ScreenplayDiagnosticCodes.UnreadableCommandRoute)
            .ShouldEqual([ScreenplayDiagnosticCodes.UnreadableCommandRoute, ScreenplayDiagnosticCodes.EventSourceNotRepresentable]);
}
