// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.AspNetCore.Http;
using Cratis.Arc.Http;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the middleware that admits every request into its rehearsal context, or refuses it with 403.
/// </summary>
/// <param name="next">The next <see cref="RequestDelegate"/>.</param>
/// <param name="requests">The <see cref="IHttpRequestContextAccessor"/> holding the current request.</param>
/// <remarks>
/// <c>UseCratisArc</c> adds it, so it runs after the authentication middleware when that is added first, which is the usual order.
/// </remarks>
public class RehearsalMiddleware(RequestDelegate next, IHttpRequestContextAccessor requests)
{
    /// <summary>
    /// Admits the request.
    /// </summary>
    /// <param name="context">The <see cref="HttpContext"/>.</param>
    /// <returns>A task for continuation.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        var request = requests.Current ?? new AspNetCoreHttpRequestContext(context);
        if (!await RehearsalAdmission.Admit(request))
        {
            return;
        }

        await next(context);
    }
}
