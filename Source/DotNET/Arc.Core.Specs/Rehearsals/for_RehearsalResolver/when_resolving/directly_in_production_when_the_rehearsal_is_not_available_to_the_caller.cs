// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_when_the_rehearsal_is_not_available_to_the_caller : given.a_rehearsal_resolver
{
    void Establish()
    {
        _options.Switching.AllowRehearsalSwitching = true;
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
        _policy.AccessTo(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(RehearsalAccess.NotAvailable);
    }

    async Task Because() => await Resolve();

    [Fact] void should_refuse_the_request_as_not_available() => _result.Refusal.ShouldEqual(RehearsalRefusal.NotAvailable);
}
