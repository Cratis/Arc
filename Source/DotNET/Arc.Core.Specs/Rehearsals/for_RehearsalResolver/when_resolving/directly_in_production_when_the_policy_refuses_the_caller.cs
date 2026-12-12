// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_when_the_policy_refuses_the_caller : given.a_rehearsal_resolver
{
    void Establish()
    {
        _options.Switching.AllowRehearsalSwitching = true;
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
        _policy.CanSelectRehearsal(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>()).Returns(false);
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request() => _result.Refusal.ShouldEqual(RehearsalRefusal.NotPermitted);
}
