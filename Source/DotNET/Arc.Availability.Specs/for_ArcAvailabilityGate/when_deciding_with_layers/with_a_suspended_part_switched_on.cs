// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class with_a_suspended_part_switched_on : given.a_host_with_overrides
{
    AvailabilityDecision _decision;

    async Task Establish()
    {
        await _suspensions.Suspend(AudienceLevel.Tenant, "acme", SuspensionSliceOf(typeof(given.Fleet.Billing.InvoiceCommand)));
        Override(AvailabilityOverridePermission.Widen, ($"part:{FeatureOf(typeof(given.Fleet.Billing.InvoiceCommand))}", AvailabilitySwitch.On));
    }

    async Task Because() => _decision = await Decide(typeof(given.Fleet.Billing.InvoiceCommand));

    [Fact] void should_keep_it_suspended() => _decision.Verdict.ShouldEqual(AvailabilityVerdict.Suspended);
}
