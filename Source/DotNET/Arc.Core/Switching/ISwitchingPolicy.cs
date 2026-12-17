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
/// Callers written against 25.59 and earlier may still call the obsolete members, which ask the current ones. A policy
/// written against 25.59 that implements only the obsolete members must implement
/// <see cref="AccessTo(ClaimsPrincipal, RehearsalDefinition, CancellationToken)"/> and
/// <see cref="OverridePermissionFor(ClaimsPrincipal, RehearsalDefinition, CancellationToken)"/>: they have no default, so a
/// policy never loses its decision silently.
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

    /// <summary>
    /// Decides whether a caller may select a rehearsal.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The declared rehearsal it wants to select.</param>
    /// <returns><see langword="true"/> if the caller may select the rehearsal; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// Kept for policies and callers compiled against 25.59 and earlier. Implement
    /// <see cref="AccessTo(ClaimsPrincipal, RehearsalDefinition, CancellationToken)"/> instead. The default asks
    /// <see cref="AccessTo(ClaimsPrincipal, RehearsalDefinition, CancellationToken)"/> and allows only
    /// <see cref="RehearsalAccess.Selectable"/>.
    /// </remarks>
    [Obsolete("Implement and call AccessTo, which also tells why a caller is refused.")]
    async ValueTask<bool> CanSelectRehearsal(ClaimsPrincipal principal, RehearsalDefinition rehearsal) =>
        await AccessTo(principal, rehearsal) == RehearsalAccess.Selectable;

    /// <summary>
    /// Decides how far a caller may override availability.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>The <see cref="AvailabilityOverridePermission"/>.</returns>
    /// <remarks>
    /// Kept for policies and callers compiled against 25.59 and earlier. Implement
    /// <see cref="OverridePermissionFor(ClaimsPrincipal, RehearsalDefinition, CancellationToken)"/> instead. Without a
    /// rehearsal there is nothing to decide for, so the default grants <see cref="AvailabilityOverridePermission.None"/>.
    /// </remarks>
    [Obsolete("Implement and call OverridePermissionFor with the rehearsal the caller works in.")]
    ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal) =>
        ValueTask.FromResult(AvailabilityOverridePermission.None);
}
