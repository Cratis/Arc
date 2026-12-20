// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

public class and_the_wall_clock_steps_back_within_the_interval : given.a_debouncer_on_a_wall_clock_that_steps_back
{
    void Because()
    {
        _debouncer.Signal();
        _clock.WallOffset = TimeSpan.FromHours(-1);
        _inner.Advance(TimeSpan.FromMilliseconds(10));
        _debouncer.Signal();
        _inner.Advance(_interval);
    }

    [Fact] void should_invoke_the_trailing_callback_once_the_interval_elapsed() => Invocations.ShouldEqual(2);
}
