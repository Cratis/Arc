// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Http;
using Cratis.Arc.Switching;
using Cratis.DependencyInjection;
using Cratis.Execution;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Rehearsals;

/// <summary>
/// Represents the <see cref="IRehearsalResolver"/> that applies the rehearsal trust rules.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Behind AuthProxy (forwarded identity proof enabled) the rehearsal and overrides are accepted only when a v3 proof covers them.</item>
/// <item>On a Development host they are accepted directly, with the override permission <c>widen</c>.</item>
/// <item>On any other host reached directly the application lock and the switching policy decide for the caller. Overrides are
/// only applied inside a rehearsal that allows them for the caller; production runs as declared.</item>
/// </list>
/// A rehearsal that is asked for and not allowed is refused, never silently ignored. Overrides that may not be applied are dropped.
/// The <see cref="RehearsalHeaders.Branch"/> header is never read.
/// </remarks>
/// <param name="rehearsals">The declared <see cref="IRehearsals"/>.</param>
/// <param name="policy">The <see cref="ISwitchingPolicy"/>.</param>
/// <param name="options">The <see cref="ArcOptions"/>.</param>
/// <param name="environment">The host environment, if any; without one the process environment decides.</param>
[IgnoreConvention]
public class RehearsalResolver(IRehearsals rehearsals, ISwitchingPolicy policy, IOptions<ArcOptions> options, IHostEnvironment? environment = null) : IRehearsalResolver
{
    readonly bool _isDevelopment = environment?.IsDevelopment() ?? RuntimeEnvironment.IsDevelopment;

    /// <inheritdoc/>
    public async ValueTask<RehearsalResolution> Resolve(IHttpRequestContext request)
    {
        var (requested, malformed) = ReadHeader(request, RehearsalHeaders.Rehearsal);
        var (overrides, overridesMalformed) = ReadHeader(request, RehearsalHeaders.AvailabilityOverrides);
        if (overridesMalformed)
        {
            overrides = null;
        }

        if (malformed || (requested is not null && !RehearsalName.IsValid(requested)))
        {
            return RehearsalResolution.Refused(RehearsalRefusal.Malformed, requested);
        }

        if (ForwardedRehearsalProof.From(request) is { } proof)
        {
            return Accept(proof.Rehearsal, proof.AvailabilityOverrides, Permission(proof.AvailabilityOverridePermission), RehearsalTrust.Proof, overridesMalformed);
        }

        if (_isDevelopment)
        {
            return Accept(requested, overrides, AvailabilityOverridePermission.Widen, RehearsalTrust.Development, overridesMalformed);
        }

        if (options.Value.ForwardedIdentity?.Enabled == true)
        {
            // Behind AuthProxy only what the proof covers is trusted. AuthProxy strips these headers from callers.
            return requested is null
                ? Accept(null, null, AvailabilityOverridePermission.None, RehearsalTrust.Default, overrides is not null || overridesMalformed)
                : RehearsalResolution.Refused(RehearsalRefusal.NotProven, requested);
        }

        if (requested is null)
        {
            return Accept(null, null, AvailabilityOverridePermission.None, RehearsalTrust.Default, overrides is not null || overridesMalformed);
        }

        if (!rehearsals.TryGet(requested, out var rehearsal))
        {
            return RehearsalResolution.Refused(RehearsalRefusal.Undeclared, requested);
        }

        if (!options.Value.Switching.AllowRehearsalSwitching)
        {
            return RehearsalResolution.Refused(RehearsalRefusal.SwitchingNotAllowed, requested);
        }

        var cancellationToken = request.RequestAborted;
        if ((await policy.AccessTo(request.User, rehearsal, cancellationToken)).ToRefusal() is { } refusal)
        {
            return RehearsalResolution.Refused(refusal, requested);
        }

        var permission = await policy.OverridePermissionFor(request.User, rehearsal, cancellationToken);
        return Accept(rehearsal.Name.Value, overrides, permission, RehearsalTrust.Policy, overridesMalformed);
    }

    static AvailabilityOverridePermission Permission(string? value) =>
        AvailabilityOverridePermissions.TryParse(value, out var permission) ? permission : AvailabilityOverridePermission.None;

    static (string? Value, bool Malformed) ReadHeader(IHttpRequestContext request, string name)
    {
        var values = request is ICanReadForwardedIdentityRequest raw
            ? raw.GetHeaderValues(name)
            : request.Headers.Where(_ => _.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(_ => _.Value).ToArray();
        return values.Count switch
        {
            0 => (null, false),
            1 when values[0].Trim().Length > 0 => (values[0].Trim(), false),
            1 => (null, false),
            _ => (null, true)
        };
    }

    RehearsalResolution Accept(string? rehearsalName, string? overrides, AvailabilityOverridePermission permission, RehearsalTrust trust, bool overridesDropped)
    {
        RehearsalDefinition? rehearsal = null;
        if (rehearsalName is not null && !rehearsals.TryGet(rehearsalName, out rehearsal))
        {
            return RehearsalResolution.Refused(RehearsalRefusal.Undeclared, rehearsalName);
        }

        if (permission == AvailabilityOverridePermission.None && overrides is not null)
        {
            overrides = null;
            overridesDropped = true;
        }

        return RehearsalResolution.Accepted(new(rehearsal, overrides, permission, trust), overridesDropped);
    }
}
