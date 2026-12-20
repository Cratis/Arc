// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class and_a_rearm_is_in_progress : given.a_listening_notifier
{
    readonly TaskCompletionSource<CancellationToken> _rearmEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseRearm = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _cancelledBeforeRearmFinished;
    bool _disposedBeforeRearmFinished;
    bool _secondDisposalCompletedBeforeRearmFinished;

    void Establish() => _rearm = cancellationToken =>
    {
        _rearmEntered.SetResult(cancellationToken);
        return _releaseRearm.Task;
    };

    async Task Because()
    {
        NotifyChange();
        var rearmToken = await _rearmEntered.Task.WaitAsync(_timeout);
        var disposal = _notifier.DisposeAsync().AsTask();
        var secondDisposal = _notifier.DisposeAsync().AsTask();
        try
        {
            _cancelledBeforeRearmFinished = rearmToken.IsCancellationRequested;
            _disposedBeforeRearmFinished = disposal.IsCompleted;
            _secondDisposalCompletedBeforeRearmFinished = secondDisposal.IsCompleted;
        }
        finally
        {
            _releaseRearm.SetResult();
        }

        await Task.WhenAll(disposal, secondDisposal).WaitAsync(_timeout);
    }

    [Fact] void should_cancel_the_running_rearm() => _cancelledBeforeRearmFinished.ShouldBeTrue();
    [Fact] void should_wait_for_the_running_rearm_before_disposing() => _disposedBeforeRearmFinished.ShouldBeFalse();
    [Fact] void should_make_concurrent_disposers_wait_for_teardown() => _secondDisposalCompletedBeforeRearmFinished.ShouldBeFalse();
    [Fact] void should_release_the_listener_once() => _stops.ShouldEqual(1);
}
