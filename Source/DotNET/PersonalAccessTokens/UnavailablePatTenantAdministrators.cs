// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>No caller is a tenant administrator until the host provides a product adapter.</summary>
internal sealed class UnavailablePatTenantAdministrators : IPatTenantAdministrators
{
    /// <inheritdoc/>
    public Task<bool> IsTenantAdministrator(VerifiedCaller caller, CancellationToken cancellationToken) => Task.FromResult(false);
}
