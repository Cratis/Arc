// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Tenancy;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>
/// Framework-created binding for revocation by an administrator in their own tenant.
/// Adapters may inspect this value but cannot create or change it.
/// </summary>
public sealed record PatTenantRevocation
{
    /// <summary>Initializes a new instance of the <see cref="PatTenantRevocation"/> class.</summary>
    /// <param name="resource">The checked resource.</param>
    /// <param name="environment">The checked environment.</param>
    /// <param name="tenant">The verified tenant.</param>
    /// <param name="administrator">The verified administrator person.</param>
    /// <param name="administratorAccount">The verified administrator account.</param>
    internal PatTenantRevocation(string resource, string environment, TenantId tenant, CallerPersonId administrator, CallerAccountKey administratorAccount)
    {
        Resource = resource;
        Environment = environment;
        Tenant = tenant;
        Administrator = administrator;
        AdministratorAccount = administratorAccount;
    }

    /// <summary>
    /// Gets the receiving resource.
    /// </summary>
    public string Resource { get; internal init; }

    /// <summary>
    /// Gets the receiving environment.
    /// </summary>
    public string Environment { get; internal init; }

    /// <summary>
    /// Gets the verified tenant.
    /// </summary>
    public TenantId Tenant { get; internal init; }

    /// <summary>
    /// Gets the verified administrator person.
    /// </summary>
    public CallerPersonId Administrator { get; internal init; }

    /// <summary>
    /// Gets the verified administrator account.
    /// </summary>
    public CallerAccountKey AdministratorAccount { get; internal init; }
}
