// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Identity.for_ForwardedIdentityAuthentication;

public class when_verifying_the_published_v3_vector : given.a_v3_signed_request
{
    ForwardedIdentityAuthenticationResult _result;
    string _canonical;

    void Establish()
    {
        InRehearsal("Staging", ForwardedIdentityForSpecs.V3Overrides, "narrow");
        SetHeader(ForwardedIdentityForSpecs.SignatureHeader, ForwardedIdentityForSpecs.V3Envelope);
    }

    void Because()
    {
        var envelope = ForwardedIdentityEnvelope.Parse(ForwardedIdentityForSpecs.V3Envelope);
        _canonical = System.Text.Encoding.UTF8.GetString(ForwardedIdentityCanonicalization.Create(ForwardedIdentitySnapshot.Capture(_context, _options), _options, envelope).CanonicalBytes);
        _result = Authenticate();
    }

    [Fact] void should_match_the_external_canonical_bytes() => _canonical.ShouldEqual(ForwardedIdentityForSpecs.V3Canonical);
    [Fact] void should_accept_the_external_mac() => _result.Failure.ShouldBeNull();
    [Fact] void should_prove_the_rehearsal() => ForwardedRehearsalProof.From(_context).Rehearsal.ShouldEqual("Staging");
}
