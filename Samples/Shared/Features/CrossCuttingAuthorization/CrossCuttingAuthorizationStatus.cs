// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.ModelBound;

namespace Samples.Features.CrossCuttingAuthorization;

/// <summary>
/// Represents a read model whose access is decided by <see cref="CrossCuttingAuthorizationQueryFilter"/>.
/// </summary>
/// <param name="Message">A human-readable status message.</param>
/// <param name="CheckedAt">The timestamp for when the status was generated.</param>
[ReadModel]
[ExemptFromAuthenticationByDefault]
public record CrossCuttingAuthorizationStatus(string Message, DateTimeOffset CheckedAt)
{
    /// <summary>
    /// Gets the current secured status.
    /// </summary>
    /// <returns>A <see cref="CrossCuttingAuthorizationStatus"/> describing the secured query execution.</returns>
    public static CrossCuttingAuthorizationStatus Secured() =>
        new("Query authorized and executed through a custom query filter.", DateTimeOffset.UtcNow);
}
