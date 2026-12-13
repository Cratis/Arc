// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_with_overrides : given.a_rehearsal_resolver
{
    void Establish()
    {
        _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";
        _policy.OverridePermissionFor(Arg.Any<ClaimsPrincipal>(), Arg.Any<RehearsalDefinition>(), Arg.Any<CancellationToken>()).Returns(AvailabilityOverridePermission.Widen);
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_production() => _result.Context.IsProduction.ShouldBeTrue();
    [Fact] void should_drop_the_overrides_since_production_runs_as_declared() => _result.Context.AvailabilityOverrides.ShouldBeNull();
    [Fact] void should_give_no_permission() => _result.Context.OverridePermission.ShouldEqual(AvailabilityOverridePermission.None);
    [Fact] void should_report_the_overrides_as_dropped() => _result.OverridesDropped.ShouldBeTrue();
}
