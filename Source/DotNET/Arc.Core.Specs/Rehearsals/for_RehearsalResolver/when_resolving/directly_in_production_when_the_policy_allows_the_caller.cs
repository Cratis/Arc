// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_when_the_policy_allows_the_caller : given.a_rehearsal_resolver
{
    void Establish()
    {
        _options.Switching.AllowRehearsalSwitching = true;
        _headers[RehearsalHeaders.Rehearsal] = "Staging";
        _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";
        _policy.AccessTo(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(RehearsalAccess.Selectable);
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(AvailabilityOverridePermission.Narrow);
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_the_rehearsal() => _result.Context.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_trust_the_policy() => _result.Context.Trust.ShouldEqual(RehearsalTrust.Policy);
    [Fact] void should_keep_the_overrides() => _result.Context.AvailabilityOverrides.ShouldEqual("v1.0123456789abcdef.AQ");
    [Fact] void should_use_the_permission_the_policy_gives_inside_the_rehearsal() => _result.Context.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Narrow);
}
