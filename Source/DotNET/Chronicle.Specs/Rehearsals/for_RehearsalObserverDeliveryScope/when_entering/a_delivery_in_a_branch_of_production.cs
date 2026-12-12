// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalObserverDeliveryScope.when_entering;

public class a_delivery_in_a_branch_of_production : given.a_delivery_scope
{
    RehearsalContext _inside;

    void Because()
    {
        using var staging = _accessor.Enter(new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default));
        using var delivery = _scope.Enter(DeliveryIn("acme~main~abcdefghij"));
        _inside = _accessor.Current;
    }

    [Fact] void should_run_the_delivery_in_production() => _inside.IsProduction.ShouldBeTrue();
}
