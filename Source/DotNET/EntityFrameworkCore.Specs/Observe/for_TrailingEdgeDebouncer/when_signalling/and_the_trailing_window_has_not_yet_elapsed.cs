// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

/// <summary>
/// The trailing invocation a second signal schedules does not run early: it waits out the full remaining interval.
/// </summary>
public class and_the_trailing_window_has_not_yet_elapsed : given.a_debouncer
{
    void Because()
    {
        _debouncer.Signal();
        _time.Advance(TimeSpan.FromMilliseconds(10));
        _debouncer.Signal();
        _time.Advance(_interval - TimeSpan.FromMilliseconds(10) - TimeSpan.FromMilliseconds(1));
    }

    [Fact] void should_not_have_invoked_the_trailing_call_yet() => Invocations.ShouldEqual(1);
}
