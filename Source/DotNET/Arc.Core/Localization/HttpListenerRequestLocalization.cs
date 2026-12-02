// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Arc.Http;

namespace Cratis.Arc.Localization;

/// <summary>
/// Applies request localization ahead of routing in the self-hosted HTTP pipeline.
/// </summary>
/// <param name="localization">The configured request localization policy.</param>
/// <param name="services">The host services for the request adapter.</param>
internal sealed class HttpListenerRequestLocalization(RequestLocalization localization, IServiceProvider services) : IHttpRequestMiddleware
{
    /// <inheritdoc/>
    public async Task<bool> InvokeAsync(HttpListenerContext context, HttpRequestDelegate next)
    {
        var request = new HttpListenerRequestContext(context, services);
        using var scope = localization.Begin(request, out var uiCulture);
        localization.ApplyResponseHeaders(request, uiCulture);
        return await next(context);
    }
}
