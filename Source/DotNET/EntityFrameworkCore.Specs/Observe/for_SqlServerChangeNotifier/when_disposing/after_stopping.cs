// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class after_stopping : given.a_listening_notifier
{
    async Task Establish() => await _notifier.StopListening().WaitAsync(_timeout);

    async Task Because() => await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);

    [Fact] void should_release_only_its_own_reference_to_the_listener() => _stops.ShouldEqual(1);
}
