// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Keeps the authenticated scheme identity and tenant visible throughout authorized command or query execution.
/// </summary>
/// <param name="accessor">The Arc principal accessor.</param>
/// <param name="runtime">The active host's authorization runtime.</param>
/// <param name="tenantIds">The cached tenant for this execution flow.</param>
/// <param name="tenantResolver">Resolves the tenant under the selected identity.</param>
public class AuthorizationPrincipalScope(
    CurrentPrincipalAccessor accessor,
    IAuthorizationPolicyRuntime runtime,
    TenantIdAccessor tenantIds,
    ITenantIdResolver tenantResolver)
{
    /// <summary>
    /// Begins an execution scope only in a fresh Arc-owned provider, isolating a selected tenant from the outer cache.
    /// </summary>
    /// <param name="principal">The selected principal.</param>
    /// <param name="services">The executing service scope.</param>
    /// <returns>The execution identity scope.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">The supplied provider is not an Arc-owned clean execution scope.</exception>
    internal IDisposable Begin(ClaimsPrincipal principal, IServiceProvider services) => Begin(principal, services, out _);

    /// <summary>
    /// Begins an execution scope and reports the tenant it was bound to (explicit, or resolved and membership-checked), or null when none was set.
    /// </summary>
    /// <param name="principal">The selected principal.</param>
    /// <param name="services">The executing service scope.</param>
    /// <param name="boundTenant">The tenant bound here, or null when none was set.</param>
    /// <returns>The execution identity scope.</returns>
    internal IDisposable Begin(ClaimsPrincipal principal, IServiceProvider services, out TenantId? boundTenant)
    {
        TenantId? captured = null;
        var scope = BeginCore(principal, services, () =>
        {
            if (tenantIds.ExplicitTenant is { } explicitTenant)
            {
                captured = explicitTenant;
                return explicitTenant;
            }

            var selectedTenant = tenantIds.ResolveVerified(tenantResolver);
            captured = selectedTenant == TenantId.NotSet ? null : selectedTenant;
            return selectedTenant;
        });
        boundTenant = captured;
        return scope;
    }

    /// <summary>
    /// Re-establishes a scope for the exact tenant bound at the original binding, without resolving the tenant again.
    /// </summary>
    /// <param name="principal">The selected principal.</param>
    /// <param name="services">The executing service scope.</param>
    /// <param name="tenant">The tenant captured at the original binding.</param>
    /// <returns>The execution identity scope.</returns>
    internal IDisposable Restore(ClaimsPrincipal principal, IServiceProvider services, TenantId tenant) =>
        BeginCore(principal, services, () => tenant);

    CombinedScope BeginCore(ClaimsPrincipal principal, IServiceProvider services, Func<TenantId> tenant)
    {
        AuthorizationExecutionScopes.Bind(services, principal);

        var arcScope = accessor.UseAuthorizationPrincipal(principal, services);
        IDisposable? hostScope = null;
        IDisposable? tenantScope = null;
        try
        {
            hostScope = runtime.BeginPrincipalScope(principal, services);
            tenantScope = tenantIds.UseAuthorizedTenant(tenant());
            return new CombinedScope(arcScope, hostScope, tenantScope);
        }
        catch
        {
            tenantScope?.Dispose();
            hostScope?.Dispose();
            arcScope.Dispose();
            throw;
        }
    }

    sealed class CombinedScope(IDisposable arcScope, IDisposable? hostScope, IDisposable tenantScope) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                tenantScope.Dispose();
            }
            finally
            {
                try
                {
                    hostScope?.Dispose();
                }
                finally
                {
                    arcScope.Dispose();
                }
            }
        }
    }
}
