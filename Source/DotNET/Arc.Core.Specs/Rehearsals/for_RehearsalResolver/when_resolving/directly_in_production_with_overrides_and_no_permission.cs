// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalResolver.when_resolving;

public class directly_in_production_with_overrides_and_no_permission : given.a_rehearsal_resolver
{
    void Establish() => _headers[RehearsalHeaders.AvailabilityOverrides] = "v1.0123456789abcdef.AQ";

    async Task Because() => await Resolve();

    [Fact] void should_drop_the_overrides() => _result.Context.AvailabilityOverrides.ShouldBeNull();
    [Fact] void should_report_the_overrides_as_dropped() => _result.OverridesDropped.ShouldBeTrue();
}
