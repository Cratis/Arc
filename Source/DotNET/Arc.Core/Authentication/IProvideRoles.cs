// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication;

/// <summary>
/// Defines a system that supplies the roles of an authenticated principal from the application's own source.
/// </summary>
/// <remarks>
/// <para>
/// The credential says who the caller is and may carry roles of its own. The roles an application actually grants are its
/// own business: a membership, an access projection, a directory. An <see cref="IProvideRoles"/> returns them, and Arc
/// <b>adds</b> them to the roles the principal already has, without duplicates. Nothing the credential said is removed.
/// </para>
/// <para>
/// A roles provider is a claims transformation that only adds roles, so it runs at the same moments: once per request after
/// authentication. Providers run in discovery order, after the <see cref="ITransformClaims"/> implementations, each seeing the
/// roles the ones before added. Return <see cref="RolesResult.Failed(AuthenticationFailureReason)"/> when the roles cannot be
/// determined. Arc caches nothing a provider returns.
/// </para>
/// </remarks>
public interface IProvideRoles
{
    /// <summary>
    /// Gets the roles to add to the principal.
    /// </summary>
    /// <param name="principal">The authenticated principal, with the roles it has so far.</param>
    /// <param name="context">The HTTP request context.</param>
    /// <returns>The roles, or a failure when they cannot be determined.</returns>
    Task<RolesResult> GetRoles(ClaimsPrincipal principal, IHttpRequestContext context);
}
