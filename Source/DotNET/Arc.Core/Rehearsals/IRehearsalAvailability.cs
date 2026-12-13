// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Defines how the availability gates of a rehearsal are evaluated for a caller.
/// </summary>
/// <remarks>
/// The caller's audiences are evaluated as in production: tenant, user and system grants only. Neither the rehearsal's own
/// preset nor rehearsal-level grants count, so a rehearsal can never make itself available. The availability engine
/// registers the implementation; without it, a rehearsal that declares availability gates is available to nobody.
/// </remarks>
public interface IRehearsalAvailability
{
    /// <summary>
    /// Decides whether every gate holds for a caller.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="gates">The <see cref="RehearsalAvailabilityGate"/> instances, all of which must hold.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns><see langword="true"/> if every gate holds; otherwise <see langword="false"/>, also when one cannot be decided.</returns>
    ValueTask<bool> IsAvailableTo(ClaimsPrincipal principal, IReadOnlyList<RehearsalAvailabilityGate> gates, CancellationToken cancellationToken = default);
}
