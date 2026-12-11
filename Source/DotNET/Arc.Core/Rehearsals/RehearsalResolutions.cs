// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Resolves the rehearsal context of a request once and keeps it with the request.
/// </summary>
internal static class RehearsalResolutions
{
    static readonly object _itemKey = new();

    /// <summary>
    /// Gets the resolution of a request, resolving it the first time.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The <see cref="RehearsalResolution"/>.</returns>
    internal static async ValueTask<RehearsalResolution> For(IHttpRequestContext request)
    {
        if (Cached(request) is { } cached)
        {
            return cached;
        }

        var resolver = request.RequestServices?.GetService<IRehearsalResolver>();
        var resolution = resolver is null
            ? RehearsalResolution.Accepted(RehearsalContext.Production)
            : await resolver.Resolve(request);
        lock (request.Items)
        {
            request.Items[_itemKey] = resolution;
        }

        return resolution;
    }

    /// <summary>
    /// Gets the resolution of a request if it has been resolved.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The <see cref="RehearsalResolution"/>, or <see langword="null"/> when not resolved yet.</returns>
    internal static RehearsalResolution? Cached(IHttpRequestContext request)
    {
        lock (request.Items)
        {
            return request.Items.TryGetValue(_itemKey, out var value) ? value as RehearsalResolution : null;
        }
    }
}
