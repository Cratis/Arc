// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// The thread that reports a change - a SaveChanges, the database listener or the debouncer timer - must return at once,
/// even while a re-query is running and further changes keep arriving; it must never be held to drain the re-queries.
/// </summary>
public class and_changes_keep_arriving_while_a_save_is_notifying : a_db_set_observe_context
{
    const string TableName = "TestEntities";

    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _received;
    TimeSpan _firstNotifyDuration;
    TimeSpan _keepNotifyingDuration;
    TimeSpan _saveDuration;
    bool _stillBlockedWhenCallsReturned;
    int _executionsWhenReleased;

    void Establish()
    {
        SeedTestData(new TestEntity { Name = "InitialEntity", IsActive = true });
        _received = [];
    }

    void Because()
    {
        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(entities =>
        {
            lock (_gate)
            {
                _received.Add(entities.ToList());
            }
        });

        _slowQueryInterceptor.Arm();
        _slowQueryInterceptor.Block();

        var worker = Task.CompletedTask;
        var blockedInTime = false;
        var workerFinished = false;
        try
        {
            var stopwatch = Stopwatch.StartNew();
            _entityChangeTracker.NotifyChange(TableName);
            _firstNotifyDuration = stopwatch.Elapsed;
            blockedInTime = _slowQueryInterceptor.WaitUntilBlocked(TimeSpan.FromSeconds(30));

            // Changes keep arriving from another thread while the re-query is blocked, followed by a save.
            worker = Task.Run(() =>
            {
                var notifying = Stopwatch.StartNew();
                for (var i = 0; i < 20; i++)
                {
                    _entityChangeTracker.NotifyChange(TableName);
                }

                _keepNotifyingDuration = notifying.Elapsed;
            });
            workerFinished = worker.Wait(TimeSpan.FromSeconds(30));

            // A save whose own notification must also return while the first re-query is still blocked. Its writes use
            // a separate context; the blocked re-query only holds the interceptor, not the connection.
            var saving = Stopwatch.StartNew();
            _entityChangeTracker.NotifyChange(TableName);
            _saveDuration = saving.Elapsed;

            _stillBlockedWhenCallsReturned = _slowQueryInterceptor.Executions == 1;
        }
        finally
        {
            _executionsWhenReleased = _slowQueryInterceptor.Executions;
            _slowQueryInterceptor.Release();
        }

        blockedInTime.ShouldBeTrue();
        workerFinished.ShouldBeTrue();
        worker.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        // Initial emission plus the blocked re-query and the single extra loop the pending changes force.
        SpinWait.SpinUntil(() => ReceivedCount() >= 3, TimeSpan.FromSeconds(30)).ShouldBeTrue();
    }

    [Fact] void should_return_from_the_first_notification_while_the_requery_runs() => _firstNotifyDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    [Fact] void should_return_from_repeated_notifications_while_the_requery_is_blocked() => _keepNotifyingDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    [Fact] void should_return_from_a_late_notification_while_the_requery_is_blocked() => _saveDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    [Fact] void should_have_kept_the_requery_blocked_until_released() => _stillBlockedWhenCallsReturned.ShouldBeTrue();
    [Fact] void should_have_run_one_requery_while_blocked() => _executionsWhenReleased.ShouldEqual(1);
    [Fact] void should_loop_once_more_for_the_pending_changes() => _slowQueryInterceptor.Executions.ShouldEqual(2);

    int ReceivedCount()
    {
        lock (_gate)
        {
            return _received.Count;
        }
    }
}
