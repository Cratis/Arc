// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Arc.Authentication;

/// <summary>
/// Represents the result of an <see cref="ITransformClaims"/>.
/// </summary>
/// <param name="Principal">The principal to continue with.</param>
/// <param name="Failure">The reason the principal could not be completed.</param>
public record ClaimsTransformationResult(ClaimsPrincipal? Principal = default, AuthenticationFailure? Failure = default)
{
    /// <summary>
    /// Creates a result that continues with the given principal.
    /// </summary>
    /// <param name="principal">The principal to continue with.</param>
    /// <returns>The result.</returns>
    public static ClaimsTransformationResult Succeeded(ClaimsPrincipal principal) => new(Principal: principal);

    /// <summary>
    /// Creates a result that refuses the request because the principal could not be completed.
    /// </summary>
    /// <param name="reason">The reason, for the server log; it is never sent to the caller.</param>
    /// <returns>The result.</returns>
    public static ClaimsTransformationResult Failed(AuthenticationFailureReason reason) => new(Failure: new(reason));
}
