// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// Completing an observation while every re-query sees another change arrive must not wait for the changes to stop:
/// the running drain has to give up at its next loop check so the cleanup can take over.
/// </summary>
public class and_the_observation_completes_while_changes_keep_arriving : a_db_set_observe_context
{
    const string TableName = "TestEntities";

    ISubject<IEnumerable<TestEntity>> _subject;
    int _sustain = 1;
    bool _blockedInTime;
    bool _completedWhileChangesKeptArriving;

    void Establish()
    {
        SeedTestData(new TestEntity { Name = "InitialEntity", IsActive = true });

        // Every re-query marks another change pending through the same path a database notifier uses,
        // without touching the shared connection.
        _slowQueryInterceptor.OnExecuting = () =>
        {
            if (Volatile.Read(ref _sustain) == 1)
            {
                _entityChangeTracker.NotifyChange(TableName);
            }
        };
    }

    void Because()
    {
        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(_ => { });

        _slowQueryInterceptor.Arm();
        _slowQueryInterceptor.Block();

        var drain = Task.Run(() => _entityChangeTracker.NotifyChange(TableName));
        _blockedInTime = _slowQueryInterceptor.WaitUntilBlocked(TimeSpan.FromSeconds(30));

        var completing = Task.Run(_subject.OnCompleted);
        _slowQueryInterceptor.Release();
        _completedWhileChangesKeptArriving = completing.Wait(TimeSpan.FromSeconds(10));

        // Stop the changes so the drain also ends on code that does not stop it.
        Volatile.Write(ref _sustain, 0);
        completing.Wait(TimeSpan.FromSeconds(30));
        drain.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_have_blocked_the_requery() => _blockedInTime.ShouldBeTrue();
    [Fact] void should_complete_while_changes_keep_arriving() => _completedWhileChangesKeptArriving.ShouldBeTrue();
}
