// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.Arc.Availability.Overrides;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Availability.for_ArcAvailabilityGate.when_deciding_with_layers;

public class in_a_rehearsal_granting_an_audience : given.a_host_with_overrides
{
    AvailabilityDecision _decision;

    void Establish() => InRehearsal(new RehearsalDefinition("Staging", string.Empty, ["Plus", "Undeclared"], [], RehearsalChronicleSettings.Default));

    async Task Because() => _decision = await Decide(typeof(PlusCommand));

    [Fact] void should_open_the_gates_it_satisfies() => _decision.IsAvailable.ShouldBeTrue();
}
