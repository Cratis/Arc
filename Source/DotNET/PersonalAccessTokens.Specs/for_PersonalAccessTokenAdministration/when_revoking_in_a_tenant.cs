// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;
using Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokenAdministration.given;

namespace Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokenAdministration;

[PerFactSpecificationLifecycle]
public class when_revoking_in_a_tenant : a_tenant_administration
{
    [Fact]
    public async Task should_let_an_administrator_revoke_another_persons_token_in_the_same_tenant_and_deny_its_next_use()
    {
        var token = await Issue();
        UseAdministrator();
        var credential = _record!.CredentialId;
        (await Revoke(credential)).ShouldEqual(PatRevokeResult.Revoked);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldBeNull();
        (await Revoke(credential)).ShouldEqual(PatRevokeResult.AlreadyRevoked);
        await _administrators.Received(2).IsTenantAdministrator(_caller, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task should_refuse_an_administrator_of_another_tenant_like_a_missing_credential()
    {
        var token = await Issue();
        UseAdministrator();
        _caller = _caller with { Tenant = new("tenant-two") };
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Refused);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldNotBeNull();
        _binding.ShouldNotBeNull();
        _binding.Tenant.ShouldEqual(_caller.Tenant!);
    }

    [Fact]
    public async Task should_refuse_a_non_administrator_before_contacting_the_authority()
    {
        await Issue();
        UseAdministrator();
        _isAdministrator = false;
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Refused);
        await ShouldNotContactAuthority();
    }

    [Theory]
    [InlineData(CallerCredentialKind.PersonalAccessToken)]
    [InlineData(CallerCredentialKind.OAuthGrant)]
    [InlineData(CallerCredentialKind.MachinePrincipal)]
    [InlineData(CallerCredentialKind.OnBehalfSession)]
    [InlineData(CallerCredentialKind.Workload)]
    [InlineData((CallerCredentialKind)99)]
    public async Task should_refuse_callers_other_than_a_browser_session(CallerCredentialKind kind)
    {
        await Issue();
        _caller = _caller with { CredentialKind = kind };
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Refused);
        await ShouldNotCheckAdministrator();
        await ShouldNotContactAuthority();
    }

    [Fact]
    public async Task should_refuse_a_delegated_caller()
    {
        await Issue();
        _caller = _caller with { Actor = new("https://delegate.example", "fake-actor") };
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Refused);
        await ShouldNotCheckAdministrator();
        await ShouldNotContactAuthority();
    }

    [Theory]
    [InlineData("resource")]
    [InlineData("environment")]
    [InlineData("person")]
    [InlineData("account")]
    [InlineData("tenant")]
    public async Task should_refuse_incomplete_bindings_before_checking_administration(string invalid)
    {
        await Issue();
        _caller = invalid switch
        {
            "resource" => _caller with { Resource = "another-resource" },
            "environment" => _caller with { Environment = "another-environment" },
            "person" => _caller with { Person = null },
            "account" => _caller with { AccountKey = null },
            "tenant" => _caller with { Tenant = null },
            _ => _caller
        };
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Refused);
        await ShouldNotCheckAdministrator();
        await ShouldNotContactAuthority();
    }

    [Fact]
    public async Task should_refuse_a_blank_credential_before_checking_administration()
    {
        await Issue();
        (await Revoke(new(" "))).ShouldEqual(PatRevokeResult.Refused);
        await ShouldNotCheckAdministrator();
        await ShouldNotContactAuthority();
    }

    [Fact]
    public async Task should_refuse_an_unknown_credential_like_another_tenants_credential()
    {
        var token = await Issue();
        UseAdministrator();
        (await Revoke(new("unknown-credential"))).ShouldEqual(PatRevokeResult.Refused);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldNotBeNull();
    }

    [Fact]
    public async Task should_report_unavailable_when_administration_cannot_be_determined()
    {
        await Issue();
        UseAdministrator();
        _administrators.IsTenantAdministrator(_caller, Arg.Any<CancellationToken>()).Returns(Task.FromException<bool>(new InvalidOperationException("Fake adapter failure")));
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Unavailable);
        await ShouldNotContactAuthority();
    }

    [Fact]
    public async Task should_record_the_administrator_in_the_revocation_binding()
    {
        await Issue();
        UseAdministrator();
        (await Revoke(_record!.CredentialId)).ShouldEqual(PatRevokeResult.Revoked);
        _binding!.Administrator.ShouldEqual(_caller.Person!);
        _binding.AdministratorAccount.ShouldEqual(_caller.AccountKey!);
    }

    void UseAdministrator() => _caller = _caller with { Person = new("person-two"), AccountKey = new("https://identity.example", "subject-two") };

    Task<PatRevokeResult> Revoke(CredentialId credential) => _administration.RevokeInTenant(credential, TestContext.Current.CancellationToken);

    Task ShouldNotCheckAdministrator() => _administrators.DidNotReceive().IsTenantAdministrator(Arg.Any<VerifiedCaller>(), Arg.Any<CancellationToken>());

    Task ShouldNotContactAuthority() => _tenantRevocation.DidNotReceive().TryRevoke(Arg.Any<PatTenantRevocation>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>());
}
