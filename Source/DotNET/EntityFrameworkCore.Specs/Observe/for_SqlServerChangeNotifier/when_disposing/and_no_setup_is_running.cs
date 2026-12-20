// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class and_no_setup_is_running : given.a_listening_notifier
{
    async Task Because() => await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);

    [Fact] void should_cancel_listening_without_waiting_for_a_rearm() => _listeningToken.IsCancellationRequested.ShouldBeTrue();
}
