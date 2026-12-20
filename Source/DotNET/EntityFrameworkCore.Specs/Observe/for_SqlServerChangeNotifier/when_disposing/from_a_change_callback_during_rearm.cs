// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.SqlClient;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class from_a_change_callback_during_rearm : given.a_listening_notifier
{
    readonly TaskCompletionSource<Exception?> _callbackFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _callbackError;

    void Establish()
    {
        _rearm = _ =>
        {
            // A dependency can fire before its re-arm finishes. Dispatch the change while setup is still in progress.
            NotifyChange();
            return Task.CompletedTask;
        };
        _onChanged = () => _callbackFinished.TrySetResult(Catch.Exception(() =>
            _notifier.DisposeAsync().AsTask().WaitAsync(_timeout).GetAwaiter().GetResult()));
    }

    async Task Because()
    {
        // Trigger a re-arm without invoking the change callback until the new dependency fires.
        NotifyChange(SqlNotificationInfo.Invalid);
        _callbackError = await _callbackFinished.Task.WaitAsync(_timeout + _timeout);
        await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);
    }

    [Fact] void should_not_wait_for_the_callback_to_return() => _callbackError.ShouldBeNull();
}
