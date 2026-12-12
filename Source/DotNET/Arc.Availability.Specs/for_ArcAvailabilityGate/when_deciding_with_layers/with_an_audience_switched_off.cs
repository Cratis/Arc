// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_an_audience_switched_off : given.a_host_with_overrides
{
    AvailabilityDecision _decision;

    async Task Establish()
    {
        await _audiences.Grant(AudienceLevel.Tenant, "acme", "Plus");
        Override(AvailabilityOverridePermission.Narrow, ("audience:Plus", AvailabilitySwitch.Off));
    }

    async Task Because() => _decision = await Decide(typeof(PlusCommand));

    [Fact] void should_close_the_gates_that_need_it() => _decision.IsAvailable.ShouldBeFalse();
}
