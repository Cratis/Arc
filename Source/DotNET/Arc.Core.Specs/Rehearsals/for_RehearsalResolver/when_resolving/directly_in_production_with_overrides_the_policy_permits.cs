// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_with_overrides_the_policy_permits : given.a_rehearsal_resolver
{
    void Establish()
    {
        _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>()).Returns(AvailabilityOverridePermission.Narrow);
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_production() => _result.Context.IsProduction.ShouldBeTrue();
    [Fact] void should_keep_the_overrides() => _result.Context.AvailabilityOverrides.ShouldEqual("v1.0123456789abcdef.AQ");
    [Fact] void should_use_the_permission_of_the_policy() => _result.Context.OverridePermission.ShouldEqual(AvailabilityOverridePermission.Narrow);
}
