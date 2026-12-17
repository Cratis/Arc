// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>No tenant revocation authority until the host provides a persistence adapter.</summary>
internal sealed class UnavailablePatTenantRevocation : IPatTenantRevocation
{
    /// <inheritdoc/>
    public Task<PatRevokeResult> TryRevoke(PatTenantRevocation revocation, CredentialId credentialId, CancellationToken cancellationToken) =>
        Task.FromResult(PatRevokeResult.Unavailable);
}
