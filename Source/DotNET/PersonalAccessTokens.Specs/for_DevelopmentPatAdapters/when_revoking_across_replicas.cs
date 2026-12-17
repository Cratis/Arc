// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Identity.Callers;
using Cratis.Arc.PersonalAccessTokens.Contract;
using Cratis.Arc.PersonalAccessTokens.for_DevelopmentPatAdapters.given;
using Cratis.Arc.PersonalAccessTokens.for_PersonalAccessTokens.given;

namespace Cratis.Arc.PersonalAccessTokens.for_DevelopmentPatAdapters;

[PerFactSpecificationLifecycle]
public class when_revoking_across_replicas : a_development_pat_installation
{
    Replica _replicaA;
    Replica _replicaB;

    async Task Establish()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var other = new PatContractFixture(_facts.Adapter, 1);
        _replicaA = new(_facts, (await _facts.GetCurrent(cancellation))!);
        _replicaB = new(other, (await other.GetCurrent(cancellation))!);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("administrator")]
    [InlineData("oauth")]
    public async Task should_refuse_the_token_on_a_warmed_replica_after_revocation(string path)
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var token = (await _replicaA.Module.Issue(TimeSpan.FromHours(1), ["read"], cancellation)).Token!;
        var raw = token.Reveal()!;
        (await _replicaB.Source.Verify(a_pat_module.Presentation(raw), cancellation)).Refusal.ShouldBeNull();

        if (path == "administrator")
        {
            _replicaA.Caller = _replicaA.Caller with { Person = new("test-administrator"), AccountKey = new("https://identity.example", "fake-administrator-subject") };
        }
        else if (path == "oauth")
        {
            _replicaA.Caller = _replicaA.Caller with { CredentialKind = CallerCredentialKind.OAuthGrant, Scopes = new HashSet<string> { "direct:pat-revoke" } };
        }

        var revoked = path == "administrator"
            ? await _replicaA.Administration.RevokeInTenant(token.CredentialId, cancellation)
            : await _replicaA.Module.Revoke(token.CredentialId, cancellation);
        revoked.ShouldEqual(PatRevokeResult.Revoked);
        (await _replicaB.Source.Verify(a_pat_module.Presentation(raw), cancellation)).Refusal.ShouldNotBeNull();
    }

    [Fact]
    public async Task should_refuse_a_tenant_revocation_from_another_tenant_on_the_shared_store()
    {
        var cancellation = TestContext.Current.CancellationToken;
        using var token = (await _replicaA.Module.Issue(TimeSpan.FromHours(1), ["read"], cancellation)).Token!;
        _replicaB.Caller = _replicaB.Caller with { Tenant = new("test-other-tenant") };
        (await _replicaB.Administration.RevokeInTenant(token.CredentialId, cancellation)).ShouldEqual(PatRevokeResult.Refused);
        (await _replicaA.Source.Verify(a_pat_module.Presentation(token.Reveal()!), cancellation)).Refusal.ShouldBeNull();
    }

    sealed class Replica
    {
        public Replica(PatContractFixture fixture, VerifiedCaller caller)
        {
            Caller = caller;
            var context = new FakeIssuanceContext(() => Caller);
            var settings = fixture.Settings with { RevocationScope = "direct:pat-revoke" };
            var adapter = fixture.Adapter;
            var administrators = Substitute.For<IPatTenantAdministrators>();
            administrators.IsTenantAdministrator(Arg.Any<VerifiedCaller>(), Arg.Any<CancellationToken>()).Returns(true);
            Module = new(settings, adapter.Authority, adapter.RecoveryEpoch, adapter.Policy, context, TimeProvider.System);
            Administration = new PersonalAccessTokenAdministration(settings, administrators, (IPatTenantRevocation)adapter.Authority, context);
            Source = new(settings, adapter.Authority, adapter.RecoveryEpoch, adapter.Policy, TimeProvider.System);
        }

        public VerifiedCaller Caller { get; set; }

        public PersonalAccessTokens Module { get; }

        public IPersonalAccessTokenAdministration Administration { get; }

        public PatCredentialSource Source { get; }
    }
}
