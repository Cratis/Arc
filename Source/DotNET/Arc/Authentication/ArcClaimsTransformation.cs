// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.AspNetCore.Http;
using Cratis.Arc.Authentication;
using Cratis.Types;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.AspNetCore.Authentication;

/// <summary>
/// An ASP.NET Core <see cref="IClaimsTransformation"/> that applies Arc's <see cref="ITransformClaims"/> and
/// <see cref="IProvideRoles"/> implementations, so they behave the same whether ASP.NET Core or Arc authenticates the caller.
/// </summary>
/// <remarks>
/// Registered when the application has not registered its own <see cref="IClaimsTransformation"/>. An application that does
/// register one keeps it, and can call this class from it to get Arc's steps too. ASP.NET Core may transform a principal more
/// than once per request; the result is remembered for the request so each step runs once. A step that refuses the request
/// makes the caller anonymous, so a protected endpoint answers 401 and the caller never continues with fewer roles than they have.
/// </remarks>
/// <param name="httpContextAccessor">The <see cref="IHttpContextAccessor"/>.</param>
/// <param name="transformations">The claims transformations.</param>
/// <param name="rolesProviders">The roles providers.</param>
/// <param name="logger">The logger.</param>
public class ArcClaimsTransformation(
    IHttpContextAccessor httpContextAccessor,
    IInstancesOf<ITransformClaims> transformations,
    IInstancesOf<IProvideRoles> rolesProviders,
    ILogger<ArcClaimsTransformation>? logger = default) : IClaimsTransformation
{
    static readonly object _resultKey = new();

    /// <inheritdoc/>
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext is null || principal.Identity?.IsAuthenticated != true)
        {
            return principal;
        }

        var transformationList = transformations.ToArray();
        var providerList = rolesProviders.ToArray();
        if (transformationList.Length == 0 && providerList.Length == 0)
        {
            return principal;
        }

        if (httpContext.Items.TryGetValue(_resultKey, out var remembered) && remembered is Remembered previous && ReferenceEquals(previous.Original, principal))
        {
            return previous.Result;
        }

        var enriched = await PrincipalEnrichment.Apply(principal, new AspNetCoreHttpRequestContext(httpContext), transformationList, providerList);
        ClaimsPrincipal result;
        if (enriched.Failure is not null)
        {
            logger?.PrincipalNotCompleted(enriched.Failure.Reason.Value);
            result = new ClaimsPrincipal(new ClaimsIdentity());
        }
        else
        {
            result = enriched.Principal!;
        }

        httpContext.Items[_resultKey] = new Remembered(principal, result);
        return result;
    }

    sealed record Remembered(ClaimsPrincipal Original, ClaimsPrincipal Result);
}
