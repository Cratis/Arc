// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_disposing;

public class and_the_callback_disposes_the_debouncer : given.a_debouncer
{
    void Establish() => _onInvoked = _debouncer.Dispose;

    void Because()
    {
        Task.Run(_debouncer.Signal).Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();
        _time.Advance(_interval);
        _debouncer.Signal();
    }

    [Fact] void should_not_invoke_again_after_disposing_from_the_callback() => Invocations.ShouldEqual(1);
}
