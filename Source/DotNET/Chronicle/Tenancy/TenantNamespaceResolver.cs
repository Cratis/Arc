// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Rehearsals;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Tenancy;
using Cratis.Chronicle;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Tenancy;

/// <summary>
/// Represents an implementation of <see cref="IEventStoreNamespaceResolver"/> that uses the tenant ID as the namespace,
/// and addresses the rehearsal of the current work within it.
/// </summary>
/// <param name="tenantIdAccessor">The <see cref="ITenantIdAccessor"/> to use.</param>
/// <param name="rehearsalAccessor">The <see cref="IRehearsalAccessor"/> giving the rehearsal of the current work, if any.</param>
[method: ActivatorUtilitiesConstructor]
public class TenantNamespaceResolver(ITenantIdAccessor tenantIdAccessor, IRehearsalAccessor? rehearsalAccessor) : IEventStoreNamespaceResolver
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TenantNamespaceResolver"/> class that always resolves production.
    /// </summary>
    /// <param name="tenantIdAccessor">The <see cref="ITenantIdAccessor"/> to use.</param>
    public TenantNamespaceResolver(ITenantIdAccessor tenantIdAccessor)
        : this(tenantIdAccessor, null)
    {
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The tenant's namespace (see <see cref="ResolveProduction"/>), addressed in the rehearsal of the current work:
    /// <c>acme~staging</c> for the rehearsal <c>Staging</c> of the tenant <c>acme</c>. That is the namespace Chronicle
    /// keeps the rehearsal's event store in, so whatever the work appends lands in the rehearsal and carries it on its
    /// event context.
    /// </remarks>
    /// <exception cref="TenantIdIsNotAValidNamespace">The tenant ID contains a comma.</exception>
    /// <exception cref="RehearsalNotAllowed">The request asked for a rehearsal it may not use.</exception>
    public EventStoreNamespaceName Resolve()
    {
        var production = ResolveProduction();
        return production.Value.Contains(RehearsalNamespaces.Separator)
            ? production
            : RehearsalNamespaces.For(production, rehearsalAccessor?.Current.Name);
    }

    /// <summary>
    /// Resolve the production namespace of the current tenant, whatever rehearsal the work runs in.
    /// </summary>
    /// <remarks>
    /// The default tenant — unset, or named <see cref="TenantId.Default"/> — maps to Chronicle's default
    /// namespace. Storage that partitions by tenant has to agree with this mapping; see
    /// <see cref="TenantId.IsDefault"/>.
    /// </remarks>
    /// <returns>The production <see cref="EventStoreNamespaceName"/>.</returns>
    /// <exception cref="TenantIdIsNotAValidNamespace">The tenant ID contains a comma. Chronicle creates a namespace the first time
    /// a name is used, so a tenant sent twice and folded into <c>acme,acme</c> would otherwise become a namespace of its own.</exception>
    public EventStoreNamespaceName ResolveProduction()
    {
        var tenantId = tenantIdAccessor.Current;
        if (tenantId.Value.Contains(','))
        {
            throw new TenantIdIsNotAValidNamespace(tenantId);
        }

        return tenantId.IsDefault
            ? EventStoreNamespaceName.Default
            : new EventStoreNamespaceName(tenantId.Value);
    }
}
