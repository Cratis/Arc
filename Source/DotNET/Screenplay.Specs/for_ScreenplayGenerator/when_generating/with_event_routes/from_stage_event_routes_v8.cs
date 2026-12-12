// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

public class from_stage_event_routes_v8 : a_generated_document
{
    void Because() => Generate(StageEventRoutesV8.ScalarSources);

    [Theory]
    [InlineData("Guarded", "Notes", "Notes", "String", "Text", null)]
    [InlineData("Input", "Ledger", "StoredLedger", "Key", "Key", null)]
    [InlineData("Negative", "Ledger", "StoredLedger", "String", null, "-9007199254740991")]
    [InlineData("NegativeAdjacent", "Ledger", "StoredLedger", "String", null, "-9007199254740990")]
    [InlineData("Positive", "Ledger", "StoredLedger", "String", null, "9007199254740991")]
    [InlineData("PositiveAdjacent", "Ledger", "StoredLedger", "String", null, "9007199254740990")]
    [InlineData("Text", "Notes", "Notes", "String", "Text_", null)]
    [InlineData("UUID", "UUIDs", "UUIDs", "Uuid", "Key", null)]
    [InlineData("Unkeyed", "Archive", "Archive", null, null, null)]
    public void should_read_scalar_wrapper_routes_without_typing_the_command_route(string name, string stream, string storedStream, string? type, string? property, string? literal)
    {
        var command = Result.Model.Slices.Single(slice => slice.Name == "S").Commands.Single(command => command.Name == name);
        var identity = new RouteIdentity("Account", stream, "StoredAccount", storedStream);
        var commandRoute = command.Authoring!.Route!;
        commandRoute.Identity.ShouldEqual(identity);
        commandRoute.StreamIdType.ShouldBeNull();
        var productionRoute = command.Produces.Single().Route;
        if (type is null)
        {
            productionRoute.ShouldBeNull();
            return;
        }

        productionRoute!.Identity.ShouldEqual(identity);
        productionRoute.StreamIdType.ShouldEqual(new TypeReferenceModel(type, false, false));
        productionRoute.StreamId.ShouldEqual(property);
        productionRoute.StreamIdLiteral.ShouldEqual(literal is null ? null : new LiteralSource(literal));
    }

    [Fact]
    public void should_withhold_the_conflicting_source_from_the_bound_application()
    {
        AssertPartialDocument();
        Bound.Value!.Model.Application.EventSources.ShouldBeEmpty();
    }

    [Fact]
    public void should_report_unrepresentable_routing_for_every_command() =>
        Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.EventSourceNotRepresentable)
            .Select(diagnostic => diagnostic.Location).ShouldEqual(
            ["Routes.M.F.S.Guarded", "Routes.M.F.S.Input", "Routes.M.F.S.Negative", "Routes.M.F.S.NegativeAdjacent",
             "Routes.M.F.S.Positive", "Routes.M.F.S.PositiveAdjacent", "Routes.M.F.S.Text", "Routes.M.F.S.UUID", "Routes.M.F.S.Unkeyed"]);

    [Fact]
    public void should_report_unreadable_routes_for_nine_commands_and_eight_productions() =>
        Result.Diagnostics.Count(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableCommandRoute).ShouldEqual(17);
}
