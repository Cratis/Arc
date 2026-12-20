// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// A change that arrives - via the in-process change tracker, the same path a database notifier uses - while an
/// earlier change's re-query is still running must not be dropped: the running re-query must loop once more for it
/// instead of leaving the observable stale with no later re-query scheduled.
/// </summary>
public class and_a_change_arrives_while_a_requery_is_running : a_db_set_observe_context
{
    const string TableName = "TestEntities";

    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _received;
    int _executionsAfterTheFirstChangeSettled;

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

        // Triggers the first (in-process) change; its re-query blocks on the interceptor before it can read.
        var insertFirstEntity = Task.Run(() => InsertDirectlyIntoDatabase(new TestEntity { Name = "FirstEntity", IsActive = true }));

        var blockedInTime = false;
        var notifiedWhileBlocked = false;
        var notifySecondChange = Task.CompletedTask;
        try
        {
            blockedInTime = _slowQueryInterceptor.WaitUntilBlocked(TimeSpan.FromSeconds(30));

            // A second change arrives directly through the change tracker - the same path a database notifier uses -
            // while the first change's re-query is blocked mid-flight. The coalescing state machine must mark it
            // pending rather than drop it: this call returns at once, without running a query of its own or touching
            // the shared connection, because the first re-query is still in flight and will loop once more for it.
            if (blockedInTime)
            {
                notifySecondChange = Task.Run(() => _entityChangeTracker.NotifyChange(TableName));
                notifiedWhileBlocked = notifySecondChange.Wait(TimeSpan.FromSeconds(30));
            }
        }
        finally
        {
            _slowQueryInterceptor.Release();
        }

        // Join both workers before asserting. The re-query is handed to the thread pool, so SaveChanges returns before
        // it finishes: also wait for the emission of the first re-query and of the extra loop the pending notification
        // forces (initial + two re-queries), so no re-query still uses the shared connection at the next write.
        var insertedInTime = insertFirstEntity.Wait(TimeSpan.FromSeconds(30));
        var notifyJoined = notifySecondChange.Wait(TimeSpan.FromSeconds(30));
        blockedInTime.ShouldBeTrue();
        notifiedWhileBlocked.ShouldBeTrue();
        insertedInTime.ShouldBeTrue();
        notifyJoined.ShouldBeTrue();
        var loopedInTime = SpinWait.SpinUntil(HasReceivedTheInitialAndBothRequeries, TimeSpan.FromSeconds(30));
        loopedInTime.ShouldBeTrue();
        _executionsAfterTheFirstChangeSettled = _slowQueryInterceptor.Executions;

        // The connection is free again; this write and its own triggered re-query run fully sequentially.
        InsertDirectlyIntoDatabase(new TestEntity { Name = "SecondEntity", IsActive = true });
        SpinWait.SpinUntil(() => LastNamesOrEmpty().Contains("SecondEntity"), TimeSpan.FromSeconds(30)).ShouldBeTrue();
    }

    [Fact] void should_have_looped_the_first_requery_for_the_pending_notification() => _executionsAfterTheFirstChangeSettled.ShouldBeGreaterThan(1);
    [Fact] void should_reflect_the_first_change_in_the_final_emission() => LastNames().ShouldContain("FirstEntity");
    [Fact] void should_reflect_the_second_change_in_the_final_emission() => LastNames().ShouldContain("SecondEntity");

    bool HasReceivedTheInitialAndBothRequeries()
    {
        lock (_gate)
        {
            return _received.Count >= 3;
        }
    }

    List<string> LastNamesOrEmpty()
    {
        lock (_gate)
        {
            return _received.Count == 0 ? [] : _received[^1].Select(entity => entity.Name).ToList();
        }
    }

    IEnumerable<string> LastNames()
    {
        lock (_gate)
        {
            return _received[^1].Select(entity => entity.Name).ToList();
        }
    }
}
