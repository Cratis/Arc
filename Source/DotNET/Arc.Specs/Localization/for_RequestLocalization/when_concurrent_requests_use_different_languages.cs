// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Resources;
using Cratis.Arc.Localization;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.Localization.for_RequestLocalization;

[Collection("UsesCurrentDirectory")]
public class when_concurrent_requests_use_different_languages
{
    static readonly ResourceManager _resources = new("Cratis.Arc.Localization.for_RequestLocalization.ValidationMessages", typeof(when_concurrent_requests_use_different_languages).Assembly);

    [Fact]
    public async Task should_localize_validation_per_request_and_keep_formatting_pinned()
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
        app.UseCratisArc();
        var validator = new ProbeValidator();
        var concurrent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrivals = 0;
        app.MapGet("/localization-probe", async (HttpContext context) =>
        {
            if (Interlocked.Increment(ref arrivals) >= 2)
            {
                concurrent.TrySetResult();
            }

            await concurrent.Task.WaitAsync(context.RequestAborted);
            var validation = await validator.ValidateAsync(new Probe(), context.RequestAborted);
            return new Observation(CultureInfo.CurrentUICulture.Name, CultureInfo.CurrentCulture.Name, 12.5m.ToString(), validation.Errors.Select(error => error.ErrorMessage).ToArray());
        });

        await app.StartAsync(cancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()), Timeout = TimeSpan.FromSeconds(10) };
        var results = await Task.WhenAll(GetObservation(client, "nb-NO", cancellationToken), GetObservation(client, "xx-XX", cancellationToken));
        var (norwegian, norwegianLanguage) = results[0];
        var (english, englishLanguage) = results[1];
        norwegianLanguage.ShouldEqual("nb-NO");
        englishLanguage.ShouldEqual("en");
        norwegian.UI.ShouldEqual(norwegianLanguage);
        english.UI.ShouldEqual(englishLanguage);
        norwegian.Formatting.ShouldEqual("da-DK");
        english.Formatting.ShouldEqual("da-DK");
        norwegian.Number.ShouldEqual(12.5m.ToString(CultureInfo.GetCultureInfo("da-DK")));
        english.Number.ShouldEqual(norwegian.Number);
        norwegian.Errors[0].ShouldNotEqual(english.Errors[0]);
        norwegian.Errors[1].ShouldEqual(_resources.GetString("Required", CultureInfo.GetCultureInfo("nb-NO")));
        english.Errors[1].ShouldEqual(_resources.GetString("Required", CultureInfo.GetCultureInfo("en")));
        norwegian.Errors[1].ShouldNotEqual(english.Errors[1]);

        // Query string and cookie values are ignored unless explicitly enabled.
        var (defaultCulture, _) = await GetObservation(client, null, cancellationToken);
        defaultCulture.UI.ShouldEqual("en");
    }

    static async Task<(Observation Body, string ContentLanguage)> GetObservation(HttpClient client, string? language, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/localization-probe?ui-culture=nb-NO");
        if (language is not null)
        {
            request.Headers.AcceptLanguage.ParseAdd(language);
        }

        request.Headers.Add("Cookie", ".AspNetCore.Culture=c%3Dnb-NO%7Cuic%3Dnb-NO");
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        response.Headers.Vary.ShouldContain("Accept-Language");
        return ((await response.Content.ReadFromJsonAsync<Observation>(cancellationToken))!, response.Content.Headers.ContentLanguage.Single());
    }

    static string RequiredDescription => _resources.GetString("Required", CultureInfo.CurrentUICulture)!;

    sealed record Probe(string? Name = null, string? Description = null);

    sealed record Observation(string UI, string Formatting, string Number, string[] Errors);

    sealed class ProbeValidator : AbstractValidator<Probe>
    {
        internal ProbeValidator()
        {
            RuleFor(probe => probe.Name).NotEmpty();
            RuleFor(probe => probe.Description).NotEmpty().WithMessage(_ => RequiredDescription);
        }
    }
}
