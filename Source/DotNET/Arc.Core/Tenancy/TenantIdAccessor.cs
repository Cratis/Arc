// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Tenancy;

/// <summary>
/// Represents the current tenant accessor and explicit <see cref="ITenantScope"/>.
/// </summary>
[Singleton, IgnoreConvention]
public class TenantIdAccessor : ITenantIdAccessor, ITenantScope
{
    static readonly AsyncLocal<TenantId?> _current = new();
    static readonly AsyncLocal<ExplicitTenantFrame?> _explicit = new();
    readonly ITenantIdResolver _tenantIdResolver;
    readonly TenantMembershipVerification? _verification;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantIdAccessor"/> class without request membership verification.
    /// </summary>
    /// <param name="tenantIdResolver">The tenant resolver.</param>
    public TenantIdAccessor(ITenantIdResolver tenantIdResolver)
        : this(tenantIdResolver, null)
    {
    }

    /// <summary>Initializes a verified request tenant accessor.</summary>
    /// <param name="tenantIdResolver">The tenant resolver.</param>
    /// <param name="verification">The request membership verifier.</param>
    internal TenantIdAccessor(ITenantIdResolver tenantIdResolver, TenantMembershipVerification? verification)
    {
        _tenantIdResolver = tenantIdResolver;
        _verification = verification;
    }

    /// <inheritdoc/>
    public TenantId Current
    {
        get
        {
            if (_explicit.Value is { } frame)
            {
                return frame.Tenant;
            }

            if (_current.Value is not null)
            {
                return _current.Value;
            }

            var result = ResolveVerified(_tenantIdResolver, principal: null, usePrincipal: false, out var verified);
            if (!verified && result != TenantId.NotSet)
            {
                _current.Value = result;
            }
            return result;
        }
    }

    /// <summary>
    /// Gets the tenant candidate for the current flow without checking membership or caching the result.
    /// </summary>
    /// <remarks>
    /// For a caller whose principal is not yet established; the owner must verify membership itself once it is.
    /// </remarks>
    internal TenantId Candidate
    {
        get
        {
            if (_explicit.Value is { } frame)
            {
                return frame.Tenant;
            }

            if (_current.Value is not null)
            {
                return _current.Value;
            }

            var tenantId = _tenantIdResolver.Resolve();
            return string.IsNullOrEmpty(tenantId) ? TenantId.NotSet : new TenantId(tenantId);
        }
    }

    /// <summary>
    /// Gets the tenant already cached on this execution flow without causing it to resolve.
    /// </summary>
    internal TenantId? Cached => _current.Value;

    /// <summary>
    /// Gets the explicitly selected tenant, if any, without consulting the resolver.
    /// </summary>
    internal TenantId? ExplicitTenant => _explicit.Value?.Tenant;

    /// <inheritdoc/>
    public IDisposable Begin(TenantId tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        if (string.IsNullOrWhiteSpace(tenant.Value))
        {
            throw new ArgumentException("A tenant ID must not be empty.", nameof(tenant));
        }

        var frame = new ExplicitTenantFrame(tenant, new object(), _explicit.Value);
        _explicit.Value = frame;

        return new ExplicitTenantScope(frame.Identity);
    }

    /// <summary>
    /// Temporarily binds tenant resolution to the identity selected for an authorized operation.
    /// </summary>
    /// <param name="tenant">The selected tenant.</param>
    /// <returns>A scope restoring the previously cached tenant.</returns>
    internal IDisposable UseAuthorizedTenant(TenantId tenant) => UseTenant(_explicit.Value?.Tenant ?? tenant);

    /// <summary>Resolves and verifies a candidate without changing the cached tenant.</summary>
    /// <param name="resolver">The operation's resolver.</param>
    /// <returns>The verified tenant candidate.</returns>
    internal TenantId ResolveVerified(ITenantIdResolver resolver) => ResolveVerified(resolver, principal: null, usePrincipal: false, out _);

    /// <summary>Resolves and verifies a candidate for a given principal without changing the cached tenant.</summary>
    /// <param name="resolver">The operation's resolver.</param>
    /// <param name="principal">The principal to verify membership for, instead of the ambient one.</param>
    /// <param name="verified">Whether membership checks ran and allowed the candidate.</param>
    /// <returns>The tenant candidate.</returns>
    /// <exception cref="TenantMembershipDenied">Membership was denied or could not be checked.</exception>
    internal TenantId ResolveVerified(ITenantIdResolver resolver, ClaimsPrincipal? principal, out bool verified) =>
        ResolveVerified(resolver, principal, usePrincipal: true, out verified);

    static TenantScope UseTenant(TenantId tenant)
    {
        var previous = _current.Value;
        _current.Value = tenant;
        return new TenantScope(previous);
    }

    TenantId ResolveVerified(ITenantIdResolver resolver, ClaimsPrincipal? principal, bool usePrincipal, out bool verified)
    {
        var tenantId = resolver.Resolve();
        var candidate = string.IsNullOrEmpty(tenantId) ? TenantId.NotSet : new TenantId(tenantId);
        verified = (usePrincipal ? _verification?.Verify(candidate, principal, resolver) : _verification?.Verify(candidate, resolver)) == true;
        return candidate;
    }

    /// <summary>
    /// Boundaries that isolate independently initiated work from the ambient tenant scope.
    /// </summary>
    internal static class Independent
    {
        /// <summary>Starts a fresh request flow.</summary>
        /// <returns>A scope restoring the previous flow.</returns>
        internal static IDisposable BeginRequest() => Begin(null);

        /// <summary>Restores the subscriber tenant without inheriting the producer's selection.</summary>
        /// <param name="tenant">The captured subscriber tenant.</param>
        /// <returns>A scope restoring the producer flow.</returns>
        internal static IDisposable BeginEmission(TenantId? tenant) => Begin(tenant);

        static IndependentFlow Begin(TenantId? tenant)
        {
            var previousExplicit = _explicit.Value;
            var previousCurrent = _current.Value;
            _explicit.Value = null;
            _current.Value = tenant;
            return new IndependentFlow(previousExplicit, previousCurrent);
        }
    }

    /// <summary>
    /// Immutable so removing a scope in one async flow cannot mutate frames inherited by another.
    /// </summary>
    /// <param name="Tenant">The tenant selected by this frame.</param>
    /// <param name="Identity">The identity of this scope across frame copies.</param>
    /// <param name="Previous">The previously selected frame.</param>
    sealed record ExplicitTenantFrame(TenantId Tenant, object Identity, ExplicitTenantFrame? Previous);

    sealed class ExplicitTenantScope(object identity) : IDisposable
    {
        public void Dispose() => _explicit.Value = Remove(_explicit.Value, identity);

        static ExplicitTenantFrame? Remove(ExplicitTenantFrame? frame, object identity)
        {
            if (frame is null || ReferenceEquals(frame.Identity, identity))
            {
                return frame?.Previous;
            }

            var previous = Remove(frame.Previous, identity);

            return ReferenceEquals(previous, frame.Previous) ? frame : frame with { Previous = previous };
        }
    }

    sealed class IndependentFlow(ExplicitTenantFrame? previousExplicit, TenantId? previousCurrent) : IDisposable
    {
        public void Dispose()
        {
            _current.Value = previousCurrent;
            _explicit.Value = previousExplicit;
        }
    }

    sealed class TenantScope(TenantId? previous) : IDisposable
    {
        public void Dispose() => _current.Value = previous;
    }
}
