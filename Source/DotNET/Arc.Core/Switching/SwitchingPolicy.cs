// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents the default <see cref="ISwitchingPolicy"/>: authenticated callers in the configured roles of <see cref="SwitchingOptions"/>.
/// </summary>
/// <param name="options">The <see cref="ArcOptions"/> holding the <see cref="SwitchingOptions"/>.</param>
[IgnoreConvention]
public class SwitchingPolicy(IOptions<ArcOptions> options) : ISwitchingPolicy
{
    /// <inheritdoc/>
    public ValueTask<bool> CanSelectRehearsal(ClaimsPrincipal principal, RehearsalDefinition rehearsal)
    {
        var switching = options.Value.Switching;
        return ValueTask.FromResult(switching.AllowRehearsalSwitching && IsInAnyRole(principal, switching.RehearsalRoles));
    }

    /// <inheritdoc/>
    public ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal)
    {
        var switching = options.Value.Switching;
        return ValueTask.FromResult(IsInAnyRole(principal, switching.OverrideRoles) ? switching.OverridePermission : AvailabilityOverridePermission.None);
    }

    static bool IsInAnyRole(ClaimsPrincipal principal, string? roles)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var required = (roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return required.Length == 0 || required.Any(principal.IsInRole);
    }
}
