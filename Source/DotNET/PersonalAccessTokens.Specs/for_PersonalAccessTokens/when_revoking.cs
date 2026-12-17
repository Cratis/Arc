// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;

namespace Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokens;

[PerFactSpecificationLifecycle]
public class when_revoking : given.a_pat_module
{
    [Theory]
    [InlineData(CallerCredentialKind.OAuthGrant)]
    [InlineData(CallerCredentialKind.MachinePrincipal)]
    [InlineData(CallerCredentialKind.OnBehalfSession)]
    [InlineData(CallerCredentialKind.Workload)]
    [InlineData((CallerCredentialKind)99)]
    public async Task should_refuse_callers_that_are_neither_a_pat_nor_a_browser_session_before_contacting_the_authority(CallerCredentialKind kind)
    {
        await Issue();
        _caller = _caller with { CredentialKind = kind };
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        _revoked.ShouldBeFalse();
        await _authority.DidNotReceive().TryRevoke(Arg.Any<PatOwner>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task should_refuse_an_unknown_credential_id_without_revoking_another_credential()
    {
        var token = await Issue();
        _caller = (await Resolver("Bearer " + token).GetCurrent()).Caller!;
        var unknown = new CredentialId("unknown-credential");
        (await _tokens.Revoke(unknown, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        _revoked.ShouldBeFalse();
        await _authority.Received(1).TryRevoke(Arg.Any<PatOwner>(), unknown, Arg.Any<CancellationToken>());
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(CallerCredentialKind.PersonalAccessToken)]
    [InlineData(CallerCredentialKind.BrowserSession)]
    public async Task should_let_the_owner_revoke_and_deny_the_token_on_the_next_use(CallerCredentialKind kind)
    {
        var token = await Issue();
        _caller = _caller with { CredentialKind = kind };
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Revoked);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldBeNull();
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.AlreadyRevoked);
    }

    [Fact]
    public async Task should_refuse_another_person_in_the_same_tenant_like_a_missing_credential()
    {
        await Issue();
        _caller = _caller with { Person = new("person-two") };
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        _revoked.ShouldBeFalse();
    }

    [Fact]
    public async Task should_refuse_the_same_person_in_another_tenant_like_a_missing_credential()
    {
        await Issue();
        _caller = _caller with { Tenant = new("tenant-two") };
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        _revoked.ShouldBeFalse();
    }

    [Theory]
    [InlineData("account")]
    [InlineData("person")]
    [InlineData("tenant")]
    public async Task should_refuse_a_browser_session_without_a_complete_owner_binding_before_contacting_the_authority(string missing)
    {
        await Issue();
        _caller = missing switch
        {
            "account" => _caller with { AccountKey = null },
            "person" => _caller with { Person = null },
            _ => _caller with { Tenant = null }
        };
        (await _tokens.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        _revoked.ShouldBeFalse();
        await _authority.DidNotReceive().TryRevoke(Arg.Any<PatOwner>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task should_let_an_oauth_grant_with_the_revocation_scope_revoke_its_own_token_and_deny_the_next_use()
    {
        var token = await Issue();
        var service = UseOAuthGrant(["direct:pat-revoke"]);
        (await service.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Revoked);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldBeNull();
    }

    [Fact]
    public async Task should_refuse_an_oauth_grant_without_the_revocation_scope_before_contacting_the_authority()
    {
        await Issue();
        var service = UseOAuthGrant(["read"]);
        (await service.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        await _authority.DidNotReceive().TryRevoke(Arg.Any<PatOwner>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task should_refuse_a_delegated_oauth_grant_even_with_the_revocation_scope()
    {
        await Issue();
        var service = UseOAuthGrant(["direct:pat-revoke"]);
        _caller = _caller with { Actor = new("https://delegate.example", "fake-actor") };
        (await service.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        await _authority.DidNotReceive().TryRevoke(Arg.Any<PatOwner>(), Arg.Any<CredentialId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task should_refuse_an_oauth_grant_with_the_scope_for_another_persons_token()
    {
        var token = await Issue();
        var service = UseOAuthGrant(["direct:pat-revoke"]);
        _caller = _caller with { Person = new("person-two") };
        (await service.Revoke(_record!.CredentialId, TestContext.Current.CancellationToken)).ShouldEqual(PatRevokeResult.Refused);
        (await Resolver("Bearer " + token).GetCurrent()).Caller.ShouldNotBeNull();
    }

    PersonalAccessTokens UseOAuthGrant(string[] scopes)
    {
        _caller = _caller with { CredentialKind = CallerCredentialKind.OAuthGrant, Scopes = scopes.ToHashSet(StringComparer.Ordinal) };
        return new(_settings with { RevocationScope = "direct:pat-revoke" }, _authority, _epochs, _policy, _context, _clock);
    }
}
