// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// The thread that reports a change - a SaveChanges, the database listener or the debouncer timer - runs its own re-query,
/// but is never held to drain the re-queries for changes that keep arriving meanwhile; other notifying threads return at once.
/// </summary>
public class and_changes_keep_arriving_while_a_save_is_notifying : a_db_set_observe_context
{
    const string TableName = "TestEntities";

    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _received;
    TimeSpan _keepNotifyingDuration;
    TimeSpan _lateNotifyDuration;
    bool _firstNotifyHeldByItsRequery;
    bool _firstNotifyReturnedWhilePendingRequeryBlocked;
    int _executionsWhenFirstNotifyReturned;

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

        var firstNotify = Task.CompletedTask;
        var blockedInTime = false;
        var secondBlockedInTime = false;
        try
        {
            firstNotify = Task.Run(() => _entityChangeTracker.NotifyChange(TableName));
            blockedInTime = _slowQueryInterceptor.WaitUntilBlocked(TimeSpan.FromSeconds(30));
            _firstNotifyHeldByItsRequery = !firstNotify.IsCompleted;

            // Changes keep arriving from other threads while the first re-query is blocked; they only mark a re-query pending.
            var notifying = Stopwatch.StartNew();
            Task.Run(() =>
            {
                for (var i = 0; i < 20; i++)
                {
                    _entityChangeTracker.NotifyChange(TableName);
                }
            }).Wait(TimeSpan.FromSeconds(30));
            _keepNotifyingDuration = notifying.Elapsed;

            var late = Stopwatch.StartNew();
            _entityChangeTracker.NotifyChange(TableName);
            _lateNotifyDuration = late.Elapsed;

            // The pending re-query blocks too; the first notification must return without waiting for it.
            _slowQueryInterceptor.OnExecuting = () =>
            {
                if (_slowQueryInterceptor.Executions == 2)
                {
                    _slowQueryInterceptor.Block();
                }
            };
            _slowQueryInterceptor.Release();

            _firstNotifyReturnedWhilePendingRequeryBlocked = firstNotify.Wait(TimeSpan.FromSeconds(10));
            secondBlockedInTime = SpinWait.SpinUntil(() => _slowQueryInterceptor.Executions >= 2, TimeSpan.FromSeconds(30));
            _executionsWhenFirstNotifyReturned = _slowQueryInterceptor.Executions;
        }
        finally
        {
            _slowQueryInterceptor.OnExecuting = null;
            _slowQueryInterceptor.Release();
        }

        blockedInTime.ShouldBeTrue();
        secondBlockedInTime.ShouldBeTrue();
        firstNotify.Wait(TimeSpan.FromSeconds(30)).ShouldBeTrue();

        // Initial emission plus the first re-query and the single extra loop the pending changes force.
        SpinWait.SpinUntil(() => ReceivedCount() >= 3, TimeSpan.FromSeconds(30)).ShouldBeTrue();
    }

    [Fact] void should_hold_the_first_notification_for_its_own_requery() => _firstNotifyHeldByItsRequery.ShouldBeTrue();
    [Fact] void should_return_from_repeated_notifications_while_the_requery_is_blocked() => _keepNotifyingDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    [Fact] void should_return_from_a_late_notification_while_the_requery_is_blocked() => _lateNotifyDuration.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    [Fact] void should_return_from_the_first_notification_without_draining_the_pending_changes() => _firstNotifyReturnedWhilePendingRequeryBlocked.ShouldBeTrue();
    [Fact] void should_have_started_the_pending_requery_when_the_first_notification_returned() => _executionsWhenFirstNotifyReturned.ShouldEqual(2);
    [Fact] void should_loop_once_more_for_the_pending_changes() => _slowQueryInterceptor.Executions.ShouldEqual(2);

    int ReceivedCount()
    {
        lock (_gate)
        {
            return _received.Count;
        }
    }
}
