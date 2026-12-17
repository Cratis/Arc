// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;
using Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokens.given;

namespace Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokenAdministration.given;

public class a_tenant_administration : a_pat_module
{
    internal IPatTenantAdministrators _administrators;
    internal IPatTenantRevocation _tenantRevocation;
    internal IPersonalAccessTokenAdministration _administration;
    internal PatTenantRevocation? _binding;
    internal bool _isAdministrator = true;

    void Establish()
    {
        _administrators = Substitute.For<IPatTenantAdministrators>();
        _administrators.IsTenantAdministrator(Arg.Any<VerifiedCaller>(), Arg.Any<CancellationToken>()).Returns(_ => _isAdministrator);
        _tenantRevocation = Substitute.For<IPatTenantRevocation>();
        _tenantRevocation.TryRevoke(Arg.Any<PatTenantRevocation>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _binding = call.Arg<PatTenantRevocation>();
            if (_record is null || call.Arg<CredentialId>() != _record.CredentialId) return PatRevokeResult.Refused;
            if ((_binding.Resource, _binding.Environment, _binding.Tenant) != (_record.Resource, _record.Environment, _record.Tenant)) return PatRevokeResult.Refused;
            if (_revoked) return PatRevokeResult.AlreadyRevoked;
            _revoked = true;
            return PatRevokeResult.Revoked;
        });
        _administration = new PersonalAccessTokenAdministration(_settings, _administrators, _tenantRevocation, _context);
    }
}
