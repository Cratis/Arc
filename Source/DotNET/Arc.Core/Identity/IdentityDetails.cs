// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Identity;

/// <summary>
/// Represents the identity details returned by <see cref="IProvideIdentityDetails"/>.
/// </summary>
/// <param name="IsUserAuthorized">Whether or not the user is authorized.</param>
/// <param name="Details">The actual details.</param>
public record IdentityDetails(bool IsUserAuthorized, object Details)
{
    /// <summary>
    /// Gets the roles the details provider grants the user, in addition to the roles the principal already holds.
    /// </summary>
    /// <remarks>
    /// The <c>/.cratis/me</c> response unions these with the principal's roles. They describe the user to the client;
    /// they do not change the principal that commands and queries are authorized against.
    /// </remarks>
    public IReadOnlyList<string> Roles { get; init; } = [];
}
