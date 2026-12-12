// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching;

/// <summary>
/// Describes what a caller can switch, for <c>/.cratis/me</c>.
/// </summary>
/// <param name="selection">The <see cref="RehearsalSelection"/> deciding what the caller may select.</param>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="policy">The <see cref="ISwitchingPolicy"/>.</param>
/// <param name="options">The <see cref="ArcOptions"/>.</param>
/// <param name="environment">The host environment, if any; without one the process environment decides.</param>
[IgnoreConvention]
public class SwitchingDiscovery(RehearsalSelection selection, IRehearsals rehearsals, ISwitchingPolicy policy, IOptions<ArcOptions> options, IHostEnvironment? environment = null)
{
    readonly bool _isDevelopment = environment?.IsDevelopment() ?? RuntimeEnvironment.IsDevelopment;

    /// <summary>
    /// Describes what a caller can switch.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>The <see cref="SwitchingStatus"/>.</returns>
    public async ValueTask<SwitchingStatus> Describe(ClaimsPrincipal principal)
    {
        var switching = options.Value.Switching;
        var tenant = _isDevelopment || switching.AllowTenantSwitching ? SwitchingStates.Selectable : SwitchingStates.Fixed;
        var user = _isDevelopment ? SwitchingStates.Selectable : SwitchingStates.Fixed;

        string rehearsal;
        AvailabilityOverridePermission overrides;
        if (_isDevelopment)
        {
            rehearsal = rehearsals.All.Count == 0 ? SwitchingStates.Fixed : SwitchingStates.Selectable;
            overrides = AvailabilityOverridePermission.Widen;
        }
        else
        {
            var selectable = await selection.For(principal);
            rehearsal = rehearsals.All.Count == 0
                ? SwitchingStates.Fixed
                : selectable.Rehearsals.Count > 0 ? SwitchingStates.Selectable : SwitchingStates.NotAllowed;
            overrides = principal.Identity?.IsAuthenticated == true ? await policy.OverridePermissionFor(principal) : AvailabilityOverridePermission.None;
        }

        return new(tenant, rehearsal, user, overrides.ToWire());
    }
}
