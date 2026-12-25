// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Emission.Commands;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ConcurrencySyntaxBuilder.when_reporting_an_omitted_scope;

public class beside_a_stated_route : Specification
{
    static readonly CommandRouteModel _route = new("Account", "Transactions", null, null, null);
    static readonly ConcurrencyModel _sameAsRoute = new(false, "Account", "Transactions", null, []);

    [Theory]
    [InlineData("same as the route", ScreenplayDiagnosticSeverity.Information, "")]
    [InlineData("event type filter", ScreenplayDiagnosticSeverity.Information, "")]
    [InlineData("definition naming every routed dimension", ScreenplayDiagnosticSeverity.Information, "")]
    [InlineData("definition with the stream id", ScreenplayDiagnosticSeverity.Information, "")]
    [InlineData("no source type", ScreenplayDiagnosticSeverity.Warning, "[source type]")]
    [InlineData("no stream type and a filter", ScreenplayDiagnosticSeverity.Warning, "[stream type]")]
    [InlineData("routed stream id", ScreenplayDiagnosticSeverity.Warning, "[stream id]")]
    [InlineData("definition without the source id", ScreenplayDiagnosticSeverity.Warning, "[event source id]")]
    [InlineData("production on another stream", ScreenplayDiagnosticSeverity.Warning, "[stream type]")]
    void should_classify_what_leaving_it_out_loses(string scenario, ScreenplayDiagnosticSeverity severity, string widened)
    {
        var diagnostics = new ScreenplayDiagnostics();
        var (scope, route, production, includesStreamId) = Arrange(scenario);

        new ConcurrencySyntaxBuilder(new ScreenplayNaming(), diagnostics)
            .ReportOmittedScope(scope, route, production is null ? [] : [production], includesStreamId, "Library.Accounts.Depositing.Deposit");

        var diagnostic = diagnostics.All.Single();
        diagnostic.Severity.ShouldEqual(severity);
        diagnostic.Message.ShouldContain(widened);
    }

    static (ConcurrencyModel Scope, CommandRouteModel Route, CommandRouteModel? Production, bool IncludesStreamId) Arrange(string scenario) => scenario switch
    {
        "same as the route" => (_sameAsRoute, _route, null, false),
        "event type filter" => (_sameAsRoute with { EventTypes = ["Deposited"] }, _route, null, false),
        "definition naming every routed dimension" => (_sameAsRoute with { EventSource = true, FromDefinition = true }, _route, null, false),
        "definition with the stream id" => (_sameAsRoute with { EventSource = true, FromDefinition = true }, _route with { StreamId = "month" }, null, true),
        "no source type" => (_sameAsRoute with { SourceType = null }, _route, null, false),
        "no stream type and a filter" => (_sameAsRoute with { StreamType = null, EventTypes = ["Deposited"] }, _route, null, false),
        "routed stream id" => (_sameAsRoute, _route with { StreamId = "month" }, null, false),
        "definition without the source id" => (_sameAsRoute with { FromDefinition = true }, _route, null, false),
        "production on another stream" => (_sameAsRoute, _route, _route with { Stream = "Fees" }, false),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario))
    };
}
