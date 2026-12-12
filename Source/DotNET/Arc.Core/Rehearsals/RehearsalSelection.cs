// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Decides what a caller may select: the rehearsals the application lock and the switching policy allow, and the override permission.
/// </summary>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="policy">The <see cref="ISwitchingPolicy"/>.</param>
/// <param name="options">The <see cref="ArcOptions"/>.</param>
[IgnoreConvention]
public class RehearsalSelection(IRehearsals rehearsals, ISwitchingPolicy policy, IOptions<ArcOptions> options)
{
    /// <summary>
    /// Determines whether the selection confirmation endpoint is offered: when rehearsal switching or overrides are configured.
    /// </summary>
    /// <param name="switching">The <see cref="SwitchingOptions"/>.</param>
    /// <returns><see langword="true"/> if the endpoint is offered; otherwise <see langword="false"/>.</returns>
    public static bool IsOffered(SwitchingOptions switching) =>
        switching.AllowRehearsalSwitching || switching.OverridePermission != AvailabilityOverridePermission.None;

    /// <summary>
    /// Gets what a caller may select.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>The <see cref="SelectableRehearsals"/>.</returns>
    public async ValueTask<SelectableRehearsals> For(ClaimsPrincipal principal)
    {
        var selectable = new List<string>();
        if (options.Value.Switching.AllowRehearsalSwitching && principal.Identity?.IsAuthenticated == true)
        {
            foreach (var rehearsal in rehearsals.All)
            {
                if (await policy.CanSelectRehearsal(principal, rehearsal))
                {
                    selectable.Add(rehearsal.Name.Value);
                }
            }
        }

        var permission = principal.Identity?.IsAuthenticated == true
            ? await policy.OverridePermissionFor(principal)
            : AvailabilityOverridePermission.None;
        return new(selectable, permission.ToWire());
    }
}
