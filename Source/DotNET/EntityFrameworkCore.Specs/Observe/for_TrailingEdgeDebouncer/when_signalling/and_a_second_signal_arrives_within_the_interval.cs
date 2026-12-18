// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

/// <summary>
/// A second signal inside the interval is not dropped: it schedules a trailing invocation once the remaining
/// interval elapses, instead of being silently discarded like a leading-edge-only debounce would.
/// </summary>
public class and_a_second_signal_arrives_within_the_interval : given.a_debouncer
{
    void Because()
    {
        _debouncer.Signal();
        _time.Advance(TimeSpan.FromMilliseconds(10));
        _debouncer.Signal();
        _time.Advance(_interval - TimeSpan.FromMilliseconds(10));
    }

    [Fact] void should_invoke_the_callback_twice() => Invocations.ShouldEqual(2);
}
