// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_when_switching_is_not_allowed : given.a_rehearsal_resolver
{
    void Establish()
    {
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
        _policy.AccessTo(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(RehearsalAccess.Selectable);
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request() => _result.Refusal.ShouldEqual(RehearsalRefusal.SwitchingNotAllowed);
}
