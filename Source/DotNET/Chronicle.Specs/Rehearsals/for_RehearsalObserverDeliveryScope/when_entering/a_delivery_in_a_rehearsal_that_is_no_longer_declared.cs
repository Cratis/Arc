// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalObserverDeliveryScope.when_entering;

public class a_delivery_in_a_rehearsal_that_is_no_longer_declared : given.a_delivery_scope
{
    RehearsalContext _inside;

    void Because()
    {
        using var delivery = _scope.Enter(DeliveryIn("acme~demo"));
        _inside = _accessor.Current;
    }

    [Fact] void should_still_run_the_delivery_in_the_rehearsal() => _inside.Name.ShouldEqual(new RehearsalName("demo"));
}
