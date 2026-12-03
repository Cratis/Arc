// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using Cratis.Arc.Localization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_the_middleware_is_placed_explicitly
{
    [Fact]
    public async Task should_respect_provider_order_without_storing_cookie_dependent_responses()
    {
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.AddCratisArc(options => options.Localization = new LocalizationOptions
        {
            SupportedUICultures = ["en", "nb-NO"],
            DefaultUICulture = "en",
            Providers = [RequestCultureProvider.QueryString, RequestCultureProvider.Cookie, RequestCultureProvider.AcceptLanguage]
        });
        await using var app = builder.Build();
        app.UseCratisRequestLocalization().UseCratisRequestLocalization();
        app.Use(async (context, next) =>
        {
            context.Response.Headers.Vary = "Origin";
            context.Response.Headers.CacheControl = "public, max-age=300";
            context.Response.Headers["Observed-Language"] = CultureInfo.CurrentUICulture.Name;
            await next(context);
        });
        app.UseCratisArc();
        app.MapGet("/localization-probe", () => 12.5m.ToString());
        await app.StartAsync(cancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };

        (string Query, string? Cookie, string Header, bool EventStream, string Expected)[] cases =
        [
            ("?ui-culture=nb-NO", "en", "en", false, "nb-NO"),
            ("?ui-culture=fr", "en", "nb-NO", false, "en"),
            ("", "fr", "nb-NO", false, "nb-NO"),
            ("", null, "nb-NO", false, "nb-NO"),
            ("?_cratisUiCulture=nb-no&ui-culture=en", "en", "en", true, "nb-NO"),
            ("?_cratisUiCulture=%6E%62&ui-culture=en", "en", "en", true, "nb-NO"),
            ("?_cratisUiCulture=nb&_cratisUiCulture=nb&ui-culture=en", "en", "en", true, "en"),
            ("?_cratisUiCulture=nb-no&ui-culture=en", "en", "en", false, "en"),
            ("?_cratisUiCulture=fr&ui-culture=nb-NO", "en", "en", true, "nb-NO")
        ];
        foreach (var (query, cookie, header, eventStream, expected) in cases)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/localization-probe{query}");
            request.Headers.AcceptLanguage.ParseAdd(header);
            if (eventStream)
            {
                request.Headers.Accept.ParseAdd("text/event-stream");
            }

            if (cookie is not null)
            {
                request.Headers.Add("Cookie", $".AspNetCore.Culture=c%3Den%7Cuic%3D{cookie}");
            }

            using var response = await client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            response.Content.Headers.ContentLanguage.Single().ShouldEqual(expected);
            response.Headers.GetValues("Observed-Language").Single().ShouldEqual(expected);
            response.Headers.Vary.ShouldContainOnly("Origin", "Accept-Language", "Cookie");
            response.Headers.CacheControl!.NoStore.ShouldBeTrue();
            response.Headers.CacheControl.Private.ShouldBeTrue();
            (await response.Content.ReadAsStringAsync(cancellationToken)).ShouldEqual(12.5m.ToString(CultureInfo.InvariantCulture));
        }
    }
}
