// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;

namespace Cratis.Arc.Queries.for_QueryHealth.when_observing_health;

public class and_the_observer_disconnects : Specification
{
    Subject<IEnumerable<QueryConnectionHealth>> _trackerUpdates;
    List<QueryHealth> _received;
    IDisposable _subscription;

    void Establish()
    {
        _trackerUpdates = new();
        _received = [];
        var tracker = Substitute.For<IQueryHealthTracker>();
        tracker.GetAllConnectionHealth().Returns([]);
        tracker.ObserveHealth().Returns(_trackerUpdates);
        _subscription = QueryHealth.ObserveHealth(tracker).Subscribe(_received.Add);
        _trackerUpdates.OnNext([]);
    }

    void Because()
    {
        _subscription.Dispose();
        _trackerUpdates.OnNext([]);
    }

    [Fact] void should_stop_observing_the_tracker() => _trackerUpdates.HasObservers.ShouldBeFalse();
    [Fact] void should_receive_the_current_snapshot_and_updates_only_while_connected() => _received.Count.ShouldEqual(2);

    void Destroy() => _trackerUpdates.Dispose();
}
