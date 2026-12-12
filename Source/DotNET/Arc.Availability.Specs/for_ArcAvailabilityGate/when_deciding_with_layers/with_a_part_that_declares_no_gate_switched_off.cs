// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_a_part_that_declares_no_gate_switched_off : given.a_host_with_overrides
{
    bool _gated;
    AvailabilityDecision _decision;

    void Establish() => Override(AvailabilityOverridePermission.Narrow, ($"part:{PathOf(typeof(SwitchableCommand))}", AvailabilitySwitch.Off));

    async Task Because()
    {
        _gated = _gate.IsGated(typeof(SwitchableCommand));
        _decision = await Decide(typeof(SwitchableCommand));
    }

    [Fact] void should_gate_the_part() => _gated.ShouldBeTrue();
    [Fact] void should_not_make_the_part_available() => _decision.IsAvailable.ShouldBeFalse();
}
