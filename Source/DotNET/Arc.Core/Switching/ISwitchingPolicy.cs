// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Switching;

/// <summary>
/// Defines the policy deciding which caller may select which rehearsal and how far it may override availability.
/// </summary>
/// <remarks>
/// The policy decides per caller. The application lock, <see cref="SwitchingOptions.AllowRehearsalSwitching"/>, is checked
/// before the policy is asked. Register your own implementation to replace the default, which reads
/// <see cref="SwitchingOptions"/>.
/// </remarks>
public interface ISwitchingPolicy
{
    /// <summary>
    /// Decides whether a caller may select a rehearsal.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The declared rehearsal it wants to select.</param>
    /// <returns><see langword="true"/> if the caller may select the rehearsal; otherwise <see langword="false"/>.</returns>
    ValueTask<bool> CanSelectRehearsal(ClaimsPrincipal principal, RehearsalDefinition rehearsal);

    /// <summary>
    /// Decides how far a caller may override availability.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>The <see cref="AvailabilityOverridePermission"/>.</returns>
    ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal);
}
