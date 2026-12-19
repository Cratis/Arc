// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.when_disposing;

public class and_a_callback_is_running : given.a_debouncer
{
    readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly ManualResetEventSlim _release = new(false);
    bool _enteredInTime;
    bool _returnedWhileRunning;
    bool _returnedAfterwards;

    void Establish() => _onInvoked = () =>
    {
        _entered.SetResult();
        _release.Wait();
    };

    void Because()
    {
        var signalling = Task.Run(_debouncer.Signal);
        _enteredInTime = _entered.Task.Wait(TimeSpan.FromSeconds(30));
        var disposing = Task.Run(_debouncer.Dispose);
        _returnedWhileRunning = disposing.Wait(TimeSpan.FromMilliseconds(200));
        _release.Set();
        _returnedAfterwards = disposing.Wait(TimeSpan.FromSeconds(30));
        signalling.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();
    }

    void Cleanup() => _release.Dispose();

    [Fact] void should_have_entered_the_callback() => _enteredInTime.ShouldBeTrue();
    [Fact] void should_not_return_from_dispose_while_the_callback_runs() => _returnedWhileRunning.ShouldBeFalse();
    [Fact] void should_return_once_the_callback_finished() => _returnedAfterwards.ShouldBeTrue();
}
