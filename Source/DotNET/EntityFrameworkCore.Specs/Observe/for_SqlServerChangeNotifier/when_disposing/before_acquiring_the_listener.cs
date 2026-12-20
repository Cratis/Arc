// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_SqlServerChangeNotifier.when_disposing;

public class before_acquiring_the_listener : given.a_notifier
{
    Task _starting;

    void Establish()
    {
        _serviceBroker.EnsureEnabled(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.Delay(Timeout.InfiniteTimeSpan, call.Arg<CancellationToken>()));
        _starting = _notifier.StartListening("TestEntities", "dbo", ["Id"], () => { });
    }

    async Task Because()
    {
        await _notifier.DisposeAsync().AsTask().WaitAsync(_timeout);
        await Catch.Exception(() => _starting.WaitAsync(_timeout));
    }

    [Fact] void should_cancel_the_start() => _starting.IsCanceled.ShouldBeTrue();
    [Fact] void should_not_release_a_listener_it_did_not_acquire() => _stops.ShouldEqual(0);
}
