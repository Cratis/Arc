// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>
/// Trusted-host check of whether a verified caller administers their own tenant in the product.
/// </summary>
public interface IPatTenantAdministrators
{
    /// <summary>
    /// Checks live product authority for the caller's verified resource, environment, and tenant.
    /// Do not cache positive results. An exception means administrator status is unknown.
    /// </summary>
    /// <param name="caller">Verified caller whose own tenant is checked.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether the caller currently administers that tenant.</returns>
    Task<bool> IsTenantAdministrator(VerifiedCaller caller, CancellationToken cancellationToken);
}
