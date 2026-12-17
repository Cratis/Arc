// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Rehearsals;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents the default <see cref="ISwitchingPolicy"/>: evaluates the gates a rehearsal declares, availability first, then authorization.
/// </summary>
/// <remarks>
/// <para>
/// A caller may select a rehearsal when it is authenticated, the rehearsal is available to it and it satisfies the rehearsal's
/// authorization policy. Availability uses the request principal, and the policy must select the same effective identity.
/// Its audiences are evaluated as in production: tenant, user and system grants only, never the
/// rehearsal's own preset or rehearsal-level grants, so a rehearsal cannot grant access to itself. A rehearsal that declares
/// neither availability nor a policy cannot be selected. Overrides follow the same rules with the gates of
/// <see cref="RehearsalDefinition.Overrides"/>, and only inside a rehearsal.
/// </para>
/// <para>
/// A Development host is open: every rehearsal is selectable and every caller may override availability both ways.
/// </para>
/// </remarks>
/// <param name="services">The <see cref="IServiceProvider"/> of the current scope, for the availability engine and the authorization policies.</param>
/// <param name="rehearsals">The <see cref="IRehearsalAccessor"/>, entered as production while the gates are evaluated.</param>
/// <param name="logger">The <see cref="ILogger"/>.</param>
/// <param name="environment">The host environment, if any; without one the process environment decides.</param>
[IgnoreConvention]
public class SwitchingPolicy(IServiceProvider services, IRehearsalAccessor rehearsals, ILogger<SwitchingPolicy> logger, IHostEnvironment? environment = null) : ISwitchingPolicy
{
    readonly bool _isDevelopment = environment?.IsDevelopment() ?? RuntimeEnvironment.IsDevelopment;

    /// <inheritdoc/>
    public async ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default)
    {
        if (_isDevelopment)
        {
            return RehearsalAccess.Selectable;
        }

        var access = await Decide(principal, rehearsal, rehearsal.Access, cancellationToken);
        return access == RehearsalAccess.Selectable && !HoldsConfiguredRehearsalRole(principal) ? RehearsalAccess.Forbidden : access;
    }

    /// <inheritdoc/>
    public async ValueTask<AvailabilityOverridePermission> OverridePermissionFor(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default)
    {
        if (_isDevelopment)
        {
            return AvailabilityOverridePermission.Widen;
        }

        var overrides = rehearsal.Overrides;
        if (overrides.Permission == AvailabilityOverridePermission.None)
        {
            return AvailabilityOverridePermission.None;
        }

        return await Decide(principal, rehearsal, overrides.Gates, cancellationToken) == RehearsalAccess.Selectable
            ? overrides.Permission
            : AvailabilityOverridePermission.None;
    }

    /// <summary>
    /// Checks the roles configured in <c>Cratis:Arc:Switching:RehearsalRoles</c>, kept from 25.59. They narrow the declared gates and never open a rehearsal on their own.
    /// </summary>
    /// <param name="principal">The caller.</param>
    /// <returns>Whether the caller holds one of the configured roles, or none are configured.</returns>
    bool HoldsConfiguredRehearsalRole(ClaimsPrincipal principal)
    {
#pragma warning disable CS0618 // Reads the setting kept for 25.59 configuration
        var configured = services.GetService<IOptions<ArcOptions>>()?.Value.Switching.RehearsalRoles;
#pragma warning restore CS0618
        var required = (configured ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return required.Length == 0 || required.Any(principal.IsInRole);
    }

    async ValueTask<RehearsalAccess> Decide(ClaimsPrincipal principal, RehearsalDefinition rehearsal, RehearsalGates gates, CancellationToken cancellationToken)
    {
        if (!gates.IsDeclared || principal.Identity?.IsAuthenticated != true)
        {
            return RehearsalAccess.Forbidden;
        }

        // The gates are evaluated as in production: whatever they read must not see the rehearsal being decided.
        using var production = rehearsals.Enter(null);
        if (gates.Availability.Count > 0 && !await IsAvailable(principal, rehearsal, gates.Availability, cancellationToken))
        {
            return RehearsalAccess.NotAvailable;
        }

        if (gates.Policy is { } policy && !await IsAuthorized(principal, rehearsal, policy, cancellationToken))
        {
            return RehearsalAccess.Forbidden;
        }

        return RehearsalAccess.Selectable;
    }

    async ValueTask<bool> IsAvailable(ClaimsPrincipal principal, RehearsalDefinition rehearsal, IReadOnlyList<RehearsalAvailabilityGate> gates, CancellationToken cancellationToken)
    {
        if (services.GetService<IRehearsalAvailability>() is not { } availability)
        {
            logger.NoRehearsalAvailability(rehearsal.Name.Value);
            return false;
        }

        return await availability.IsAvailableTo(principal, gates, cancellationToken);
    }

    async ValueTask<bool> IsAuthorized(ClaimsPrincipal principal, RehearsalDefinition rehearsal, string policy, CancellationToken cancellationToken)
    {
        if (services.GetService<IAuthorizationPolicyRuntime>() is not { } runtime)
        {
            logger.NoAuthorizationPolicyRuntime(rehearsal.Name.Value, policy);
            return false;
        }

        try
        {
            var resolution = await runtime.Resolve([new AuthorizationRequirement([]) { Policy = policy }], services, cancellationToken);
            if (await resolution.SelectPrincipal(principal, services, cancellationToken) is not { } selected ||
                !AuthorizationPrincipalIdentity.Same(principal, selected))
            {
                return false;
            }

            var context = new AuthorizationPolicyContext(selected, typeof(RehearsalDefinition), rehearsal)
            {
                Services = services,
                RequestCancellation = cancellationToken
            };
            return await resolution.IsAuthorized(context, services, cancellationToken);
        }
        catch (InvalidAuthorizationConfiguration exception)
        {
            logger.InvalidAuthorizationPolicy(rehearsal.Name.Value, policy, exception);
            return false;
        }
    }
}
