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

namespace Cratis.Arc.Switching;

/// <summary>
/// Represents the default <see cref="ISwitchingPolicy"/>: evaluates the gates a rehearsal declares, availability first, then authorization.
/// </summary>
/// <remarks>
/// <para>
/// A caller may select a rehearsal when it is authenticated, the rehearsal is available to it and it satisfies the rehearsal's
/// authorization policy. Both gates use the principal selected by the policy, or the request principal when no policy is declared.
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
    public async ValueTask<RehearsalAccess> AccessTo(ClaimsPrincipal principal, RehearsalDefinition rehearsal, CancellationToken cancellationToken = default) =>
        _isDevelopment ? RehearsalAccess.Selectable : await Decide(principal, rehearsal, rehearsal.Access, cancellationToken);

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

    async ValueTask<RehearsalAccess> Decide(ClaimsPrincipal principal, RehearsalDefinition rehearsal, RehearsalGates gates, CancellationToken cancellationToken)
    {
        if (!gates.IsDeclared)
        {
            return RehearsalAccess.Forbidden;
        }

        // The gates are evaluated as in production: whatever they read must not see the rehearsal being decided.
        using var production = rehearsals.Enter(null);
        if (gates.Policy is not { } policy)
        {
            return await CheckAvailability(principal, rehearsal, gates.Availability, cancellationToken);
        }

        if (await ResolvePolicy(principal, rehearsal, policy, cancellationToken) is not { } resolved)
        {
            return RehearsalAccess.Forbidden;
        }

        var access = await CheckAvailability(resolved.Principal, rehearsal, gates.Availability, cancellationToken);
        return access == RehearsalAccess.Selectable && !await IsAuthorized(resolved.Resolution, resolved.Principal, rehearsal, policy, cancellationToken)
            ? RehearsalAccess.Forbidden
            : access;
    }

    async ValueTask<RehearsalAccess> CheckAvailability(ClaimsPrincipal principal, RehearsalDefinition rehearsal, IReadOnlyList<RehearsalAvailabilityGate> gates, CancellationToken cancellationToken)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return RehearsalAccess.Forbidden;
        }

        if (gates.Count == 0)
        {
            return RehearsalAccess.Selectable;
        }

        if (services.GetService<IRehearsalAvailability>() is not { } availability)
        {
            logger.NoRehearsalAvailability(rehearsal.Name.Value);
            return RehearsalAccess.NotAvailable;
        }

        return await availability.IsAvailableTo(principal, gates, cancellationToken)
            ? RehearsalAccess.Selectable
            : RehearsalAccess.NotAvailable;
    }

    async ValueTask<(IAuthorizationPolicyResolution Resolution, ClaimsPrincipal Principal)?> ResolvePolicy(
        ClaimsPrincipal principal,
        RehearsalDefinition rehearsal,
        string policy,
        CancellationToken cancellationToken)
    {
        if (services.GetService<IAuthorizationPolicyRuntime>() is not { } runtime)
        {
            logger.NoAuthorizationPolicyRuntime(rehearsal.Name.Value, policy);
            return null;
        }

        try
        {
            var resolution = await runtime.Resolve([new AuthorizationRequirement([]) { Policy = policy }], services, cancellationToken);
            var selected = await resolution.SelectPrincipal(principal, services, cancellationToken);
            return selected is null ? null : (resolution, selected);
        }
        catch (InvalidAuthorizationConfiguration exception)
        {
            logger.InvalidAuthorizationPolicy(rehearsal.Name.Value, policy, exception);
            return null;
        }
    }

    async ValueTask<bool> IsAuthorized(
        IAuthorizationPolicyResolution resolution,
        ClaimsPrincipal principal,
        RehearsalDefinition rehearsal,
        string policy,
        CancellationToken cancellationToken)
    {
        try
        {
            var context = new AuthorizationPolicyContext(principal, typeof(RehearsalDefinition), rehearsal)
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
