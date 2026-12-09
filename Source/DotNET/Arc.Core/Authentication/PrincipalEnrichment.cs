// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication;

/// <summary>
/// Applies <see cref="ITransformClaims"/> and <see cref="IProvideRoles"/> implementations to an authenticated principal.
/// </summary>
/// <remarks>
/// Used by <see cref="Authentication"/> for hosts that authenticate through Arc, and by hosts that authenticate through
/// ASP.NET Core, so the two behave the same.
/// </remarks>
public static class PrincipalEnrichment
{
    /// <summary>
    /// Applies the transformations in order, then the roles providers in order.
    /// </summary>
    /// <param name="principal">The authenticated principal.</param>
    /// <param name="context">The HTTP request context.</param>
    /// <param name="transformations">The claims transformations.</param>
    /// <param name="rolesProviders">The roles providers.</param>
    /// <returns>The principal to continue with, or the failure that refused the request.</returns>
    public static async Task<ClaimsTransformationResult> Apply(
        ClaimsPrincipal principal,
        IHttpRequestContext context,
        IEnumerable<ITransformClaims> transformations,
        IEnumerable<IProvideRoles> rolesProviders)
    {
        foreach (var transformation in transformations)
        {
            var transformed = await transformation.Transform(principal, context);
            if (transformed.Failure is not null)
            {
                return new(Failure: transformed.Failure);
            }

            if (transformed.Principal?.Identity?.IsAuthenticated != true)
            {
                return ClaimsTransformationResult.Failed("A claims transformation returned a principal that is not authenticated.");
            }

            principal = transformed.Principal;
        }

        foreach (var provider in rolesProviders)
        {
            var provided = await provider.GetRoles(principal, context);
            if (provided.Failure is not null)
            {
                return new(Failure: provided.Failure);
            }

            principal = WithRoles(principal, provided.Roles ?? []);
        }

        return ClaimsTransformationResult.Succeeded(principal);
    }

    static ClaimsPrincipal WithRoles(ClaimsPrincipal principal, IEnumerable<string> roles)
    {
        var missing = roles.Where(role => !principal.IsInRole(role)).Distinct().ToArray();
        if (missing.Length == 0)
        {
            return principal;
        }

        // The handler's principal is not changed: a handler may hand out the same instance again.
        var enriched = new ClaimsPrincipal(principal);
        var identity = new ClaimsIdentity("Arc.Roles", ClaimTypes.Name, ClaimTypes.Role);
        foreach (var role in missing)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, role));
        }

        enriched.AddIdentity(identity);
        return enriched;
    }
}
