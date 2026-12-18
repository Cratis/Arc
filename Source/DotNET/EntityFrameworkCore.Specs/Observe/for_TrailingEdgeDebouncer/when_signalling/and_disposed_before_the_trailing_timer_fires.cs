// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

/// <summary>
/// Disposing a debouncer with a trailing invocation still pending cancels it; the callback never runs for it.
/// </summary>
public class and_disposed_before_the_trailing_timer_fires : given.a_debouncer
{
    void Because()
    {
        _debouncer.Signal();
        _time.Advance(TimeSpan.FromMilliseconds(10));
        _debouncer.Signal();
        _debouncer.Dispose();
        _time.Advance(_interval);
    }

    [Fact] void should_only_have_invoked_the_leading_call() => Invocations.ShouldEqual(1);
}
