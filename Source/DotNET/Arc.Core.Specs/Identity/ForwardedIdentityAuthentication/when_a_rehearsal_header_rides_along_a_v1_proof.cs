// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Identity.for_ForwardedIdentityAuthentication;

public class when_a_rehearsal_header_rides_along_a_v1_proof : given.a_v3_signed_request
{
    ForwardedIdentityAuthenticationResult _result;

    void Establish()
    {
        SignWith("v1");
        SetHeader(RehearsalHeaders.Rehearsal, "Staging");
    }

    void Because() => _result = Authenticate();

    [Fact] void should_still_authenticate_the_caller() => _result.Principal.ShouldNotBeNull();
    [Fact] void should_prove_nothing_about_the_rehearsal() => ForwardedRehearsalProof.From(_context).ShouldBeNull();
}
