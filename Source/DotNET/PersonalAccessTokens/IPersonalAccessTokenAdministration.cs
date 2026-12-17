// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>
/// Revocation by a verified tenant administrator with a non-delegated browser session.
/// </summary>
public interface IPersonalAccessTokenAdministration
{
    /// <summary>
    /// Revokes a credential in the caller's verified tenant at the receiving resource and environment.
    /// The caller cannot select a tenant. Refused revocations do not disclose whether a credential exists.
    /// </summary>
    /// <param name="credentialId">Non-secret credential identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The revocation outcome.</returns>
    Task<PatRevokeResult> RevokeInTenant(CredentialId credentialId, CancellationToken cancellationToken = default);
}
