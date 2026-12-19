// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// A change reported while the initial snapshot is being read may not be in that snapshot. The observation must
/// requery for it once it is ready instead of dropping it.
/// </summary>
public class and_a_change_arrives_while_the_observation_starts : a_db_set_observe_context
{
    const string TableName = "TestEntities";

    ISubject<IEnumerable<TestEntity>> _subject;
    int _notified;
    bool _requeried;

    void Establish()
    {
        SeedTestData(new TestEntity { Name = "InitialEntity", IsActive = true });

        // Report a change from inside the initial snapshot query, the way a commit landing during startup does.
        _slowQueryInterceptor.OnExecuting = () =>
        {
            if (Interlocked.Exchange(ref _notified, 1) == 0)
            {
                _entityChangeTracker.NotifyChange(TableName);
            }
        };
        _slowQueryInterceptor.Arm();
    }

    void Because()
    {
        _subject = _dbContext.TestEntities.Observe();
        _requeried = SpinWait.SpinUntil(() => _slowQueryInterceptor.Executions >= 2, TimeSpan.FromSeconds(10));
    }

    [Fact] void should_have_reported_the_change_during_the_initial_snapshot() => _notified.ShouldEqual(1);
    [Fact] void should_requery_for_the_change() => _requeried.ShouldBeTrue();

    void Destroy() => _subject?.OnCompleted();
}
