// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_connecting_to_an_observable_query_stream
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_bind_query_arguments_and_only_honor_supported_selectors_when_configured(bool configureLocalization)
    {
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        var address = GetAddress();
        var builder = ArcApplication.CreateBuilder();
        builder.AddCratisArc(options =>
        {
            options.Hosting.ApplicationUrl = address;
            if (configureLocalization)
            {
                options.Localization = new LocalizationOptions { SupportedUICultures = ["en", "nb-NO"], DefaultUICulture = "nb-NO" };
            }
        });
        builder.Services.AddSingleton(Substitute.For<ICommandHandlerProviders>());
        builder.Services.AddSingleton(Substitute.For<IObservableQueryEmissionGuards>());
        builder.Services.AddSingleton<IQueryPerformerProviders>(services =>
        {
            var performer = new ModelBoundQueryPerformer(
                typeof(Probe),
                typeof(Probe).FullName!,
                typeof(Probe).GetMethod(nameof(Probe.Stream))!,
                services.GetRequiredService<IServiceProviderIsService>(),
                services.GetRequiredService<IAuthorizationEvaluator>());
            var provider = Substitute.For<IQueryPerformerProviders>();
            provider.Performers.Returns([performer]);
            provider.TryGetPerformersFor(performer.FullyQualifiedName, out Arg.Any<IQueryPerformer?>()).Returns(call =>
            {
                call[1] = performer;
                return true;
            });
            return provider;
        });
        await using var app = builder.Build();
        app.UseCratisArc();
        await app.StartAsync(cancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.Accept.ParseAdd("text/event-stream");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var baseline = await GetStreamResult(client, string.Empty, cancellationToken);

        foreach (var (selector, expected) in new[] { ("nb-no", "nb-NO"), ("fr-FR", "en"), ("nb", "nb-NO"), ("nb_NO", "en"), ("%6E%62", "nb-NO"), ("nb&_cratisUiCulture=nb", "en") })
        {
            var result = await GetStreamResult(client, $"&_cratisUiCulture={selector}", cancellationToken);
            result.ShouldEqual(configureLocalization ? (expected, $"{expected}/probe") : baseline);
        }

        if (!configureLocalization)
        {
            baseline.Header.ShouldBeNull();
        }
    }

    static async Task<(string? Header, string? Payload)> GetStreamResult(HttpClient client, string selector, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"/localized-stream?value=probe{selector}", cancellationToken);
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentType!.MediaType.ShouldEqual("text/event-stream");
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var data = body.Split('\n').First(line => line.StartsWith("data:", StringComparison.Ordinal));
        using var result = JsonDocument.Parse(data[5..]);
        return (response.Content.Headers.ContentLanguage.SingleOrDefault(), result.RootElement.GetProperty("data").GetString());
    }

    static string GetAddress()
    {
        using var portProbe = new TcpListener(IPAddress.Loopback, 0);
        portProbe.Start();
        return $"http://127.0.0.1:{((IPEndPoint)portProbe.LocalEndpoint).Port}/";
    }

    public record Probe
    {
        [Path("/localized-stream")]
        public static async IAsyncEnumerable<string> Stream(string value)
        {
            await Task.Yield();
            yield return $"{CultureInfo.CurrentUICulture.Name}/{value}";
        }
    }
}
