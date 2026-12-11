// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_a_slice_switched_off : given.a_host_with_overrides
{
    AvailabilityDecision _switchedOff;
    AvailabilityDecision _other;

    void Establish() => Override(AvailabilityOverridePermission.Narrow, ($"part:{PathOf(typeof(given.Fleet.Quality.ScoresReadModel))}", AvailabilitySwitch.Off));

    async Task Because()
    {
        _switchedOff = await Decide(typeof(given.Fleet.Quality.ScoresReadModel));
        _other = await Decide(typeof(given.Fleet.Billing.InvoiceCommand));
    }

    [Fact] void should_not_make_the_part_available() => _switchedOff.IsAvailable.ShouldBeFalse();
    [Fact] void should_say_why() => _switchedOff.Causes.ShouldContainOnly(ArcAvailabilityGate.SwitchedOff);
    [Fact] void should_leave_another_slice_to_its_own_gates() => _other.Causes.ShouldNotContain(ArcAvailabilityGate.SwitchedOff);
}
