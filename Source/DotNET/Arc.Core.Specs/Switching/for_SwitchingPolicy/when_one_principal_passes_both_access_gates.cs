// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching.for_SwitchingPolicy.given;

namespace Cratis.Arc.Switching.for_SwitchingPolicy;

public class when_one_principal_passes_both_access_gates : Specification
{
    ClaimsPrincipal _caller;
    SwitchingPolicy _policy;
    RehearsalAccess _access;

    void Establish()
    {
        _caller = a_switching_policy.Caller(true);
        _policy = a_switching_policy.WithPrincipals(_caller, _caller, _caller);
    }

    async Task Because() => _access = await _policy.AccessTo(_caller, a_switching_policy.Rehearsal(true, true), TestContext.Current.CancellationToken);

    [Fact] void should_offer_the_rehearsal() => _access.ShouldEqual(RehearsalAccess.Selectable);
}
