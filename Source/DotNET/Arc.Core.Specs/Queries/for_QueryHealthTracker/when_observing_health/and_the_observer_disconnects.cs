// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Arc.Queries.for_QueryHealthTracker.when_observing_health;

public class and_the_observer_disconnects : Specification
{
    QueryHealthTracker _tracker;
    List<IEnumerable<QueryConnectionHealth>> _received;
    WeakReference _healthStream;

    void Establish()
    {
        _tracker = new();
        _received = [];
    }

    void Because()
    {
        _healthStream = ObserveAndDisconnect();
        _tracker.RemoveConnection("connection");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    [Fact] void should_not_keep_the_health_stream_attached() => _healthStream.IsAlive.ShouldBeFalse();
    [Fact] void should_receive_only_the_snapshot_delivered_while_connected() => _received.Count.ShouldEqual(1);

    void Destroy() => _tracker.Dispose();

    [MethodImpl(MethodImplOptions.NoInlining)]
    WeakReference ObserveAndDisconnect()
    {
        var healthStream = _tracker.ObserveHealth();
        healthStream.Subscribe(_received.Add).Dispose();
        return new WeakReference(healthStream);
    }
}
