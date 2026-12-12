// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class behind_auth_proxy_with_a_rehearsal_header_the_proof_does_not_cover : given.a_rehearsal_resolver
{
    void Establish()
    {
        BehindAuthProxy();
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request() => _result.Refusal.ShouldEqual(RehearsalRefusal.NotProven);
}
