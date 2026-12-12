// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Identity.for_ForwardedIdentityAuthentication;

public class when_verifying_a_v3_proof_covering_a_rehearsal : given.a_v3_signed_request
{
    ForwardedIdentityAuthenticationResult _result;
    ForwardedRehearsalProof _proof;

    void Establish()
    {
        InRehearsal("Staging", "v1.0123456789abcdef.AQ", "narrow");
        SignWith("v3");
    }

    void Because()
    {
        _result = Authenticate();
        _proof = ForwardedRehearsalProof.From(_context);
    }

    [Fact] void should_authenticate_the_caller() => _result.Principal.ShouldNotBeNull();
    [Fact] void should_prove_the_rehearsal() => _proof.Rehearsal.ShouldEqual("Staging");
    [Fact] void should_prove_the_overrides() => _proof.AvailabilityOverrides.ShouldEqual("v1.0123456789abcdef.AQ");
    [Fact] void should_prove_the_override_permission() => _proof.AvailabilityOverridePermission.ShouldEqual("narrow");
}
