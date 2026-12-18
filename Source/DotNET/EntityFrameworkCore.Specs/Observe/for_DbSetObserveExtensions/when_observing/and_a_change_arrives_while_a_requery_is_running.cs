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
    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _received;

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

        _slowQueryInterceptor.WaitUntilBlocked(TimeSpan.FromSeconds(2)).ShouldBeTrue();

        // A second change arrives on this (test) thread while the first change's re-query is blocked mid-flight.
        // The coalescing state machine must mark it pending rather than drop it: this call returns at once, without
        // running a query of its own, because the first re-query is still in flight and will loop once more for it.
        InsertDirectlyIntoDatabase(new TestEntity { Name = "SecondEntity", IsActive = true });

        _slowQueryInterceptor.Release();

        insertFirstEntity.Wait(TimeSpan.FromSeconds(2));
    }

    [Fact] void should_have_run_the_query_more_than_once() => _slowQueryInterceptor.Executions.ShouldBeGreaterThan(1);
    [Fact] void should_reflect_the_first_change_in_the_final_emission() => LastNames().ShouldContain("FirstEntity");
    [Fact] void should_reflect_the_second_change_in_the_final_emission() => LastNames().ShouldContain("SecondEntity");

    IEnumerable<string> LastNames()
    {
        lock (_gate)
        {
            return _received[^1].Select(entity => entity.Name).ToList();
        }
    }
}
