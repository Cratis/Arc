// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Switching;

/// <summary>
/// Defines the policy deciding which caller may select which rehearsal and how far it may override availability inside it.
/// </summary>
/// <remarks>
/// The policy decides per caller. The application lock, <see cref="SwitchingOptions.AllowRehearsalSwitching"/>, is checked
/// before the policy is asked. Register your own implementation to replace the default, which evaluates the gates the
/// rehearsal declares (<see cref="RehearsalDefinition.Access"/> and <see cref="RehearsalDefinition.Overrides"/>).
/// </remarks>
public interface ISwitchingPolicy
{
    /// <summary>
    /// Decides whether a caller may select a rehearsal.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The declared rehearsal it wants to select.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="RehearsalAccess"/>.</returns>
    ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Decides how far a caller may override availability inside a rehearsal it may select.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The rehearsal the caller works in. Production has no overrides outside Development.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="AvailabilityOverridePermission"/>.</returns>
    ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default);
}
