// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication;

/// <summary>
/// Defines a system that enriches the authenticated principal before anything uses it.
/// </summary>
/// <remarks>
/// <para>
/// An <see cref="IAuthenticationHandler"/> says who the caller is: the first handler that recognizes the request decides, and
/// handlers do not combine. A claims transformation is what the application adds on top of that, whichever handler
/// authenticated the caller: the roles it keeps in its own store, a tenant, a claim derived from another. It is the
/// counterpart of ASP.NET Core's <c>IClaimsTransformation</c>, which a lightweight Arc.Core host does not have, and of the
/// claims transformation of Arc for TypeScript, Go, Python, Kotlin and Elixir.
/// </para>
/// <para>
/// Transformations run once per request after a handler authenticated the caller, in discovery order, each receiving what
/// the one before returned. They never run for an anonymous caller or after a failed authentication. <see cref="IProvideRoles"/>
/// implementations run after them. Return <see cref="ClaimsTransformationResult.Failed(AuthenticationFailureReason)"/> when
/// the principal cannot be completed: the request is refused as not authenticated and the caller never continues with
/// fewer roles than they have. A principal that is not authenticated is refused the same way. An exception is a server
/// failure. Nothing a transformation returns is cached; the source it reads decides how fresh its answer is.
/// </para>
/// </remarks>
public interface ITransformClaims
{
    /// <summary>
    /// Transforms the authenticated principal.
    /// </summary>
    /// <param name="principal">The authenticated principal.</param>
    /// <param name="context">The HTTP request context.</param>
    /// <returns>The result of the transformation.</returns>
    Task<ClaimsTransformationResult> Transform(ClaimsPrincipal principal, IHttpRequestContext context);
}
