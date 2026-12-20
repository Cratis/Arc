// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class and_a_cancellation_callback_throws : given.a_listening_notifier
{
    readonly TaskCompletionSource _rearmEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseRearm = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _cancellationInvoked = new(TaskCreationOptions.RunContinuationsAsynchronously);

    void Establish() => _rearm = async token =>
    {
        await using var registration = token.Register(() =>
        {
            _cancellationInvoked.SetResult();
            throw new InvalidOperationException();
        });
        _rearmEntered.SetResult();
        await _releaseRearm.Task;
    };

    async Task Because()
    {
        NotifyChange();
        await _rearmEntered.Task.WaitAsync(_timeout);
        var disposal = _notifier.DisposeAsync().AsTask();
        try
        {
            await _cancellationInvoked.Task.WaitAsync(_timeout);
        }
        finally
        {
            _releaseRearm.SetResult();
        }

        await Catch.Exception(() => disposal.WaitAsync(_timeout));
    }

    [Fact] void should_release_the_listener_despite_the_callback_failure() => _stops.ShouldEqual(1);
}
