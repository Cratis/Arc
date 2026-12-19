// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

public class and_the_trailing_callback_throws : given.a_debouncer
{
    readonly InvalidOperationException _failure = new();
    Exception? _exception;

    void Establish() => _onInvoked = () =>
    {
        if (Invocations == 2)
        {
            throw _failure;
        }
    };

    void Because()
    {
        _debouncer.Signal();
        _time.Advance(TimeSpan.FromMilliseconds(10));
        _debouncer.Signal();
        _exception = Catch.Exception(() => _time.Advance(_interval));
    }

    [Fact] void should_not_let_the_exception_escape_the_timer() => _exception.ShouldBeNull();
    [Fact] void should_report_the_failure() => _failures.ShouldContainOnly(_failure);
    [Fact] void should_have_invoked_twice() => Invocations.ShouldEqual(2);
}
