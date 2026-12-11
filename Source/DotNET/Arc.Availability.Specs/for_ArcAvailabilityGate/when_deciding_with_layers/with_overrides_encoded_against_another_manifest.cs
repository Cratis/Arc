// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_overrides_encoded_against_another_manifest : given.a_host_with_overrides
{
    AvailabilityDecision _decision;

    async Task Establish()
    {
        await _audiences.Grant(AudienceLevel.Tenant, "acme", "Plus");
        _context = _context with
        {
            AvailabilityOverrides = "v1.0000000000000000.Ag",
            OverridePermission = AvailabilityOverridePermission.Widen
        };
    }

    async Task Because() => _decision = await Decide(typeof(PlusCommand));

    [Fact] void should_drop_them_and_decide_from_the_gates() => _decision.IsAvailable.ShouldBeTrue();
}
