// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Localization.for_RequestLocalization;

public class when_the_next_middleware_throws : Specification
{
    (string Formatting, string UI) _inside;
    (string Formatting, string UI) _outside;
    (string Formatting, string UI) _original;
    Exception? _error;

    async Task Because()
    {
        var services = new ServiceCollection();
        services.Configure<ArcOptions>(options => options.Localization = new LocalizationOptions
        {
            SupportedUICultures = ["en", "nb-NO"],
            DefaultUICulture = "en"
        });
        await using var provider = services.BuildServiceProvider();
        var builder = new ApplicationBuilder(provider);
        builder.Use(next => async context =>
        {
            _original = CurrentCultures();
            _error = await Catch.Exception(() => next(context));
            _outside = CurrentCultures();
        });
        builder.UseCratisRequestLocalization();
        builder.Run(async _ =>
        {
            await Task.Yield();
            _inside = CurrentCultures();
            throw new RequestFailed();
        });
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = "nb-NO";
        var previous = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            await builder.Build()(context);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = previous;
        }
    }

    [Fact] void should_use_request_cultures_before_the_exception() => _inside.ShouldEqual((string.Empty, "nb-NO"));
    [Fact] void should_propagate_the_exception() => _error.ShouldBeOfExactType<RequestFailed>();
    [Fact] void should_restore_both_original_cultures() => _outside.ShouldEqual(_original);

    static (string Formatting, string UI) CurrentCultures() => (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);

    sealed class RequestFailed : Exception;
}
