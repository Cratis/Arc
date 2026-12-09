// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authentication;

/// <summary>
/// Represents the result of an <see cref="IProvideRoles"/>.
/// </summary>
/// <param name="Roles">The roles to add.</param>
/// <param name="Failure">The reason the roles could not be determined.</param>
public record RolesResult(IEnumerable<string>? Roles = default, AuthenticationFailure? Failure = default)
{
    /// <summary>
    /// Creates a result with the roles to add.
    /// </summary>
    /// <param name="roles">The roles to add.</param>
    /// <returns>The result.</returns>
    public static RolesResult Provided(IEnumerable<string> roles) => new(Roles: roles);

    /// <summary>
    /// Creates a result that refuses the request because the roles could not be determined.
    /// </summary>
    /// <param name="reason">The reason, for the server log; it is never sent to the caller.</param>
    /// <returns>The result.</returns>
    public static RolesResult Failed(AuthenticationFailureReason reason) => new(Failure: new(reason));
}
