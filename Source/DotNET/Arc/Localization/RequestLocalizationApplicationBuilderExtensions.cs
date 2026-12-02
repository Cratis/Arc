// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc;
using Cratis.Arc.AspNetCore.Http;
using Cratis.Arc.AspNetCore.Localization;
using Cratis.Arc.Localization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;

namespace Microsoft.AspNetCore.Builder;

/// <summary>
/// Adds Arc request UI-culture negotiation to an ASP.NET Core pipeline.
/// </summary>
public static class RequestLocalizationApplicationBuilderExtensions
{
    /// <summary>
    /// Identifies the ASP.NET Core invariant request middleware on a pipeline.
    /// </summary>
    internal const string InvariantMiddlewareKey = "Cratis.Arc.InvariantRequestCulture";

    const string LocalizationMiddlewareKey = "Cratis.Arc.RequestLocalization";

    /// <summary>
    /// Uses <see cref="ArcOptions.Localization"/> to localize subsequent middleware and endpoints. Does nothing when
    /// localization is not configured or has already been installed on this pipeline.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <returns>The application builder for continuation.</returns>
    /// <exception cref="ConflictingRequestLocalization">The invariant request middleware is already installed.</exception>
    public static IApplicationBuilder UseCratisRequestLocalization(this IApplicationBuilder app)
    {
        if (app.Properties.ContainsKey(LocalizationMiddlewareKey) ||
            app.ApplicationServices.GetService<IOptions<ArcOptions>>()?.Value.Localization is not { } options)
        {
            return app;
        }

        if (app.Properties.ContainsKey(InvariantMiddlewareKey))
        {
            throw new ConflictingRequestLocalization();
        }

        var localization = new RequestLocalization(options);
        app.Properties[LocalizationMiddlewareKey] = true;
        return app.Use(next => async context =>
        {
            var existingFeature = context.Features.Get<IRequestCultureFeature>();
            if (existingFeature is ArcRequestCultureFeature)
            {
                // An upstream error handler can re-execute after the original culture scope has unwound.
                using var reexecution = new RequestCultureScope(existingFeature.RequestCulture.Culture, existingFeature.RequestCulture.UICulture);
                await next(context);
                return;
            }

            if (existingFeature is not null)
            {
                throw new ConflictingRequestLocalization();
            }

            var request = new AspNetCoreHttpRequestContext(context);
            using var scope = localization.Begin(request, out var uiCulture);
            var feature = new ArcRequestCultureFeature(new RequestCulture(CultureInfo.CurrentCulture, uiCulture));
            context.Features.Set<IRequestCultureFeature>(feature);
            context.Response.OnStarting(() =>
            {
                if (!ReferenceEquals(context.Features.Get<IRequestCultureFeature>(), feature))
                {
                    throw new ConflictingRequestLocalization();
                }

                localization.ApplyResponseHeaders(request, uiCulture);
                return Task.CompletedTask;
            });
            await next(context);
        });
    }

    /// <summary>
    /// Refuses to install the explicit invariant middleware if Arc has a request localization policy.
    /// </summary>
    /// <param name="app">The application builder.</param>
    /// <exception cref="ConflictingRequestLocalization">Arc request localization is configured.</exception>
    internal static void RejectArcLocalization(IApplicationBuilder app)
    {
        if (app.ApplicationServices.GetService<IOptions<ArcOptions>>()?.Value.Localization is not null)
        {
            throw new ConflictingRequestLocalization();
        }
    }

    sealed class ArcRequestCultureFeature(RequestCulture culture) : RequestCultureFeature(culture, provider: null);
}
