// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_keeping_the_original_invariant_setup
{
    [Fact]
    public async Task should_ignore_the_request_language_and_leave_the_response_headers_unchanged()
    {
        var previous = (CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture);
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
            builder.UseInvariantCulture();
            builder.AddCratisArc();
            await using var app = builder.Build();
            app.UseInvariantCulture();
            app.UseCratisRequestLocalization();
            app.UseCratisArc();
            app.MapGet("/localization-probe", () => $"{CultureInfo.CurrentCulture.Name}|{CultureInfo.CurrentUICulture.Name}");
            await app.StartAsync(cancellationToken);
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nb-NO");
            using var response = await client.GetAsync("/localization-probe", cancellationToken);
            response.EnsureSuccessStatusCode();
            response.Content.Headers.ContentLanguage.ShouldBeEmpty();
            response.Headers.Vary.ShouldBeEmpty();
            (await response.Content.ReadAsStringAsync(cancellationToken)).ShouldEqual("|");
        }
        finally
        {
            (CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture) = previous;
        }
    }

    [Fact]
    public async Task should_reject_an_explicit_invariant_middleware_when_localization_is_configured()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc(options => options.Localization = new LocalizationOptions
        {
            SupportedUICultures = ["en"],
            DefaultUICulture = "en"
        });
        await using var app = builder.Build();
        var error = Catch.Exception(() => app.UseInvariantCulture());
        error.ShouldBeOfExactType<Cratis.Arc.AspNetCore.Localization.ConflictingRequestLocalization>();
    }
}
