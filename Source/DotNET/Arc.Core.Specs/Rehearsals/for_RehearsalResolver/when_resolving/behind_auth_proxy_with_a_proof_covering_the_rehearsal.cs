// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class behind_auth_proxy_with_a_proof_covering_the_rehearsal : given.a_rehearsal_resolver
{
    void Establish()
    {
        BehindAuthProxy();
        _headers[RehearsalHeaders.Rehearsal] = "staging";
        ProvenByAuthProxy("staging", "v1.0123456789abcdef.AQ", "narrow");
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_the_declared_rehearsal() => _result.Context.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_trust_the_proof() => _result.Context.Trust.ShouldEqual(RehearsalTrust.Proof);
    [Fact] void should_keep_the_proven_overrides() => _result.Context.AvailabilityOverrides.ShouldEqual("v1.0123456789abcdef.AQ");
    [Fact] void should_use_the_proven_permission() => _result.Context.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Narrow);
}
