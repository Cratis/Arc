// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Decides what a caller may select: the rehearsals the application lock and the switching policy allow, and the override
/// permission inside one of them.
/// </summary>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="policy">The <see cref="ISwitchingPolicy"/>.</param>
/// <param name="options">The <see cref="ArcOptions"/>.</param>
/// <param name="environment">The host environment, if any; without one the process environment decides.</param>
[IgnoreConvention]
public class RehearsalSelection(IRehearsals rehearsals, ISwitchingPolicy policy, IOptions<ArcOptions> options, IHostEnvironment? environment = null)
{
    readonly bool _isDevelopment = environment?.IsDevelopment() ?? RuntimeEnvironment.IsDevelopment;

    /// <summary>
    /// Determines whether the selection confirmation endpoint is offered: when rehearsal switching is allowed.
    /// </summary>
    /// <param name="switching">The <see cref="SwitchingOptions"/>.</param>
    /// <returns><see langword="true"/> if the endpoint is offered; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// Overrides are only possible inside a rehearsal, so they are confirmed with it.
    /// </remarks>
    public static bool IsOffered(SwitchingOptions switching) => switching.AllowRehearsalSwitching;

    /// <summary>
    /// Decides why a caller may not select a rehearsal.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The declared rehearsal.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="RehearsalRefusal"/>, or <see langword="null"/> when the caller may select it.</returns>
    /// <remarks>
    /// The application lock is checked first, except on a Development host, which is always open.
    /// </remarks>
    public async ValueTask<RehearsalRefusal?> RefusalFor(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default)
    {
        if (!_isDevelopment && !options.Value.Switching.AllowRehearsalSwitching)
        {
            return RehearsalRefusal.SwitchingNotAllowed;
        }

        return (await policy.AccessTo(principal, rehearsal, cancellationToken)).ToRefusal();
    }

    /// <summary>
    /// Decides whether a caller may select a rehearsal and, when not, who to ask.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="rehearsal">The declared rehearsal.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="RehearsalAccess"/>. A closed application lock is <see cref="RehearsalAccess.Forbidden"/>: the application owner opens it.</returns>
    public async ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) =>
        await RefusalFor(principal, rehearsal, cancellationToken) switch
        {
            null => RehearsalAccess.Selectable,
            RehearsalRefusal.NotAvailable => RehearsalAccess.NotAvailable,
            _ => RehearsalAccess.Forbidden
        };

    /// <summary>
    /// Gets what a caller may select.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <param name="requested">The rehearsal the caller asks to select or keep, if any. The override permission and the refusal are for this one.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="SelectableRehearsals"/>.</returns>
    public async ValueTask<SelectableRehearsals> For(ClaimsPrincipal principal, string? requested = null, CancellationToken cancellationToken = default)
    {
        var selectable = new List<string>();
        var refusals = new Dictionary<string, RehearsalRefusal>(StringComparer.OrdinalIgnoreCase);
        foreach (var rehearsal in rehearsals.All)
        {
            if (await RefusalFor(principal, rehearsal, cancellationToken) is { } refused)
            {
                refusals[rehearsal.Name.Value] = refused;
            }
            else
            {
                selectable.Add(rehearsal.Name.Value);
            }
        }

        if (string.IsNullOrWhiteSpace(requested))
        {
            return new(selectable, AvailabilityOverridePermission.None.ToWire());
        }

        if (!RehearsalName.IsValid(requested) || !rehearsals.TryGet(requested, out var definition))
        {
            return new(selectable, AvailabilityOverridePermission.None.ToWire(), RehearsalRefusal.Undeclared.ToWire());
        }

        if (refusals.TryGetValue(definition.Name.Value, out var refusal))
        {
            return new(selectable, AvailabilityOverridePermission.None.ToWire(), refusal.ToWire());
        }

        var permission = await policy.OverridePermissionFor(principal, definition, cancellationToken);
        return new(selectable, permission.ToWire());
    }
}
