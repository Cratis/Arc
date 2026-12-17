// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>
/// Trusted-host persistence contract for administrator revocation within a verified tenant.
/// </summary>
/// <remarks>
/// Use the same authoritative store as <see cref="IPatAuthority"/> and make revocation linearizable against
/// <see cref="IPatAuthority.ReadAuthoritative"/>. Do not consult audit projections or positive caches.
/// </remarks>
public interface IPatTenantRevocation
{
    /// <summary>
    /// Atomically matches the credential's resource, environment, and tenant, and revokes it if they match.
    /// Treat a credential outside that boundary exactly like a missing credential.
    /// </summary>
    /// <remarks>
    /// Commit one secret-free audit snapshot naming the administrator in the same transaction as
    /// <see cref="PatRevokeResult.Revoked"/>. Do not commit a snapshot on
    /// <see cref="PatRevokeResult.AlreadyRevoked"/>, <see cref="PatRevokeResult.Refused"/>, or <see cref="PatRevokeResult.Unavailable"/>.
    /// </remarks>
    /// <param name="revocation">Framework-verified tenant and administrator binding.</param>
    /// <param name="credentialId">Non-secret credential identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The atomic revocation outcome.</returns>
    Task<PatRevokeResult> TryRevoke(PatTenantRevocation revocation, CredentialId credentialId, CancellationToken cancellationToken);
}
