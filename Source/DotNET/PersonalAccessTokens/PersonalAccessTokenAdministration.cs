// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens;

/// <summary>Checks current administrator authority before requesting tenant-bound revocation.</summary>
/// <param name="settings">The receiving installation.</param>
/// <param name="administrators">The live tenant administrator check.</param>
/// <param name="revocation">The authority's tenant revocation port.</param>
/// <param name="context">The current verified caller context.</param>
internal sealed class PersonalAccessTokenAdministration(
    PatSettings settings,
    IPatTenantAdministrators administrators,
    IPatTenantRevocation revocation,
    IPatIssuanceContext context) : IPersonalAccessTokenAdministration
{
    /// <inheritdoc/>
    public async Task<PatRevokeResult> RevokeInTenant(CredentialId credentialId, CancellationToken cancellationToken = default)
    {
        try
        {
            var caller = await context.GetCurrent(cancellationToken);
            if (!PatValidation.HasOwner(caller, settings) || caller is not { CredentialKind: CallerCredentialKind.BrowserSession, Actor: null })
            {
                return PatRevokeResult.Refused;
            }

            if (string.IsNullOrWhiteSpace(credentialId?.Value) || !await administrators.IsTenantAdministrator(caller, cancellationToken))
            {
                return PatRevokeResult.Refused;
            }

            var binding = new PatTenantRevocation(caller.Resource, caller.Environment, caller.Tenant!, caller.Person!, caller.AccountKey!);
            return await revocation.TryRevoke(binding, credentialId, cancellationToken);
        }
        catch (Exception)
        {
            return PatRevokeResult.Unavailable;
        }
    }
}
