// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class behind_auth_proxy_with_overrides_the_proof_does_not_cover : given.a_rehearsal_resolver
{
    void Establish()
    {
        BehindAuthProxy();
        _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";
    }

    async Task Because() => await Resolve();

    [Fact] void should_run_in_production() => _result.Context.IsProduction.ShouldBeTrue();
    [Fact] void should_drop_the_overrides() => _result.Context.AvailabilityOverrides.ShouldBeNull();
    [Fact] void should_report_the_overrides_as_dropped() => _result.OverridesDropped.ShouldBeTrue();
}
