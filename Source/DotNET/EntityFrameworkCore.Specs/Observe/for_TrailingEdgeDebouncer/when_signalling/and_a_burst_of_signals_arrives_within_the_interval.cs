// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

/// <summary>
/// Many signals coalesced inside one interval still produce a single trailing invocation, not one per signal.
/// </summary>
public class and_a_burst_of_signals_arrives_within_the_interval : given.a_debouncer
{
    void Because()
    {
        _debouncer.Signal();
        for (var i = 0; i < 5; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(5));
            _debouncer.Signal();
        }

        _time.Advance(_interval);
    }

    [Fact] void should_invoke_the_callback_exactly_twice() => Invocations.ShouldEqual(2);
}
