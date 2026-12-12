// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_widening_overrides_and_only_the_narrow_permission : given.a_host_with_overrides
{
    AvailabilityDecision _audience;
    AvailabilityDecision _part;

    void Establish() => Override(
        AvailabilityOverridePermission.Narrow,
        ("audience:Plus", AvailabilitySwitch.On),
        ($"part:{FeatureOf(typeof(given.Fleet.Billing.InvoiceCommand))}", AvailabilitySwitch.On));

    async Task Because()
    {
        _audience = await Decide(typeof(PlusCommand));
        _part = await Decide(typeof(given.Fleet.Billing.InvoiceCommand));
    }

    [Fact] void should_not_grant_the_audience() => _audience.IsAvailable.ShouldBeFalse();
    [Fact] void should_not_switch_the_part_on() => _part.IsAvailable.ShouldBeFalse();
}
