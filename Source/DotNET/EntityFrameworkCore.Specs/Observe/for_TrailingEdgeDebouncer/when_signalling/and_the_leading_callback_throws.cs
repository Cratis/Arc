// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_signalling;

public class and_the_leading_callback_throws : given.a_debouncer
{
    readonly InvalidOperationException _failure = new();
    Exception? _exception;

    void Establish() => _onInvoked = () =>
    {
        if (Invocations == 1)
        {
            throw _failure;
        }
    };

    void Because()
    {
        _exception = Catch.Exception(_debouncer.Signal);
        _time.Advance(_interval);
        _debouncer.Signal();
    }

    [Fact] void should_not_let_the_exception_escape_the_signal() => _exception.ShouldBeNull();
    [Fact] void should_report_the_failure() => _failures.ShouldContainOnly(_failure);
    [Fact] void should_invoke_again_in_the_next_window() => Invocations.ShouldEqual(2);
}
