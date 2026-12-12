// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalObserverDeliveryScope.when_entering;

public class a_delivery_in_a_rehearsal : given.a_delivery_scope
{
    RehearsalContext _inside;
    RehearsalContext _after;

    void Because()
    {
        using (_scope.Enter(DeliveryIn("acme~staging")))
        {
            _inside = _accessor.Current;
        }

        _after = _accessor.Current;
    }

    [Fact] void should_run_the_delivery_in_the_declared_rehearsal() => _inside.Name.ShouldEqual(new RehearsalName("Staging"));
    [Fact] void should_leave_the_rehearsal_after_the_delivery() => _after.IsProduction.ShouldBeTrue();
}
