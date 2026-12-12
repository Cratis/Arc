// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class in_a_rehearsal_suspending_a_slice : given.a_host_with_overrides
{
    AvailabilityDecision _suspended;
    AvailabilityDecision _other;

    void Establish()
    {
        InRehearsal(new RehearsalDefinition("Staging", string.Empty, ["Plus", "Preview"], [SuspensionSliceOf(typeof(given.Fleet.Billing.InvoiceCommand))], RehearsalChronicleSettings.Default));
        Override(AvailabilityOverridePermission.Widen, ($"part:{FeatureOf(typeof(given.Fleet.Billing.InvoiceCommand))}", AvailabilitySwitch.On));
    }

    async Task Because()
    {
        _suspended = await Decide(typeof(given.Fleet.Billing.InvoiceCommand));
        _other = await Decide(typeof(given.Fleet.Quality.ScoresReadModel));
    }

    [Fact] void should_suspend_it_whatever_the_overrides_say() => _suspended.Verdict.ShouldEqual(AvailabilityVerdict.Suspended);
    [Fact] void should_leave_another_slice_to_its_gates() => _other.IsAvailable.ShouldBeTrue();
}
