// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_overrides_and_no_permission : given.a_host_with_overrides
{
    AvailabilityDecision _decision;

    async Task Establish()
    {
        await _audiences.Grant(AudienceLevel.Tenant, "acme", "Plus");
        Override(AvailabilityOverridePermission.None, ("audience:Plus", AvailabilitySwitch.Off));
    }

    async Task Because() => _decision = await Decide(typeof(PlusCommand));

    [Fact] void should_apply_nothing() => _decision.IsAvailable.ShouldBeTrue();
}
