// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Microsoft.Extensions.Hosting;

namespace Cratis.Arc.Queries.for_WebSocketOriginGate;

[Collection("UsesCurrentDirectory")]
public class when_connecting_to_the_hub_through_the_aspnet_host
{
    const string Trusted = "https://trusted.test";
    const string Other = "https://elsewhere.test";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(Trusted)]
    [InlineData("*")]
    public async Task should_apply_the_configured_origins_and_only_run_the_query_when_connected(string? configured)
    {
        IList<string>? allowed = configured is null ? null : configured.Length == 0 ? [] : [configured];
        await using var host = await an_origin_probe_host.Start(allowed, false, an_origin_probe_host.RegisterHubQuery);
        if (configured == Trusted)
        {
            (await host.Upgrade("/.cratis/queries/ws", Other)).ShouldEqual(HttpStatusCode.Forbidden);
            host.Probe.Queries.ShouldEqual(0);
        }

        var queries = 0;
        foreach (var (origin, connects) in ProductionOrigins(configured))
        {
            (await host.SubscribesToHubQuery(origin)).ShouldEqual(connects);
            queries += connects ? 1 : 0;
            host.Probe.Queries.ShouldEqual(queries);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(Trusted)]
    public async Task should_only_add_loopback_origins_in_development_when_unconfigured(string? configured)
    {
        IList<string>? allowed = configured is null ? null : configured.Length == 0 ? [] : [configured];
        await using var host = await an_origin_probe_host.Start(allowed, false, an_origin_probe_host.RegisterHubQuery, environment: Environments.Development);

        foreach (var (origin, connects) in DevelopmentOrigins(configured))
        {
            (await host.Upgrade("/.cratis/queries/ws", origin)).ShouldEqual(connects ? HttpStatusCode.SwitchingProtocols : HttpStatusCode.Forbidden);
        }
    }

    static (string? Origin, bool Connects)[] ProductionOrigins(string? configured) => configured switch
    {
        null => [(Other, false), (an_origin_probe_host.Same, true), ("http://localhost:5173", false), (null, true)],
        "" => [(Other, false), (an_origin_probe_host.Same, true), (null, true)],
        Trusted => [(Other, false), ("null", false), ("", false), (Trusted, true), (an_origin_probe_host.Same, true), (null, true)],
        _ => [(Other, true), ("null", true)]
    };

    static (string Origin, bool Connects)[] DevelopmentOrigins(string? configured) => configured is null
        ? [
            ("http://localhost:5173", true),
            ("https://127.42.0.1:5173", true),
            ("http://[::1]:5173", true),
            ("http://localhost.evil.test:5173", false),
            ("http://user@localhost:5173", false),
            ("null", false)
        ]
        : [("http://localhost:5173", false)];
}
