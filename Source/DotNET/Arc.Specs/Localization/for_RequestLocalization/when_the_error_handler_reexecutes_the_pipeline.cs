// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_the_error_handler_reexecutes_the_pipeline
{
    [Fact]
    public async Task should_render_the_error_page_using_the_cultures_selected_for_the_request()
    {
        var cancellationToken = global::Xunit.TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.AddCratisArc(options => options.Localization = new LocalizationOptions
        {
            SupportedUICultures = ["en", "nb-NO"],
            DefaultUICulture = "en",
            FormattingCulture = "da-DK"
        });
        await using var app = builder.Build();
        app.UseExceptionHandler("/error");
        app.UseCratisArc();
        app.MapGet("/localization-probe", context =>
        {
            // If localization runs again, it will incorrectly pick the changed header.
            context.Request.Headers.AcceptLanguage = "en";
            throw new ProbeFailed();
        });
        app.MapGet("/error", () => $"{CultureInfo.CurrentUICulture.Name}/{CultureInfo.CurrentCulture.Name}");
        await app.StartAsync(cancellationToken);

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nb-NO");
        using var response = await client.GetAsync("/localization-probe", cancellationToken);
        response.StatusCode.ShouldEqual(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentLanguage.Single().ShouldEqual("nb-NO");
        (await response.Content.ReadAsStringAsync(cancellationToken)).ShouldEqual("nb-NO/da-DK");
    }

    sealed class ProbeFailed : Exception;
}
