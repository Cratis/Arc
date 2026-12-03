// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_negotiating_over_the_core_http_host
{
    [Fact]
    public async Task should_select_supported_languages_by_quality_and_match_with_invariant_formatting()
    {
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        var builder = ArcApplication.CreateBuilder();
        var address = GetAddress();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cratis:Arc:Localization:SupportedUICultures:0"] = "en",
            ["Cratis:Arc:Localization:SupportedUICultures:1"] = "nb-NO",
            ["Cratis:Arc:Localization:SupportedUICultures:2"] = "fr",
            ["Cratis:Arc:Localization:DefaultUICulture"] = "en",
            ["Cratis:Arc:Localization:Aliases:no"] = "nb",
            ["Cratis:Arc:Localization:Providers:0"] = "Cookie",
            ["Cratis:Arc:Localization:Providers:1"] = "AcceptLanguage"
        });
        builder.AddCratisArc(options => options.Hosting.ApplicationUrl = address);
        builder.Services.AddSingleton(Substitute.For<ICommandHandlerProviders>());
        builder.Services.AddSingleton(Substitute.For<IQueryPerformerProviders>());
        await using var app = builder.Build();
        app.UseCratisArc();
        app.EndpointMapper.MapGet("/localization-probe", request =>
        {
            request.SetResponseHeader("Cache-Control", "public, max-age=300");
            return request.WriteResponseAsJson($"{CultureInfo.CurrentUICulture.Name}/{12.5m}", typeof(string));
        });
        await app.StartAsync(cancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) };

        (string? Header, string? Cookie, string Expected)[] cases =
        [
            ("nb-NO;q=0.2, fr-CA;q=0.8", null, "fr"),
            ("NB;q=0.8, en;q=0.4", null, "nb-NO"),
            ("no-NO", null, "nb-NO"),
            ("nb-NO;q=0.5, fr;q=0.5", null, "nb-NO"),
            ("en;q=0.5, fr;q=0.8", "nb-NO", "nb-NO"),
            ("en;q=0.5, fr;q=0.8", "xx", "fr"),
            ("nb-NO;q=0, fr;q=1.001, fr;q=oops, fr_FR, *", null, "en"),
            ("xx-XX", null, "en"),
            (null, null, "en")
        ];
        foreach (var (header, cookie, expected) in cases)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/localization-probe");
            if (header is not null)
            {
                request.Headers.TryAddWithoutValidation("accept-language", header);
            }

            if (cookie is not null)
            {
                request.Headers.Add("Cookie", $".AspNetCore.Culture=c%3Den%7Cuic%3D{cookie}");
            }

            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            response.Content.Headers.ContentLanguage.Single().ShouldEqual(expected);
            response.Headers.Vary.ShouldContainOnly("Accept-Language", "Cookie");
            response.Headers.CacheControl!.NoStore.ShouldBeTrue();
            response.Headers.CacheControl.Private.ShouldBeTrue();
            (await response.Content.ReadAsStringAsync(cancellationToken)).ShouldEqual($"\"{expected}/{12.5m.ToString(CultureInfo.InvariantCulture)}\"");
        }
    }

    static string GetAddress()
    {
        using var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        return $"http://127.0.0.1:{((IPEndPoint)portProbe.LocalEndpoint).Port}/";
    }
}
