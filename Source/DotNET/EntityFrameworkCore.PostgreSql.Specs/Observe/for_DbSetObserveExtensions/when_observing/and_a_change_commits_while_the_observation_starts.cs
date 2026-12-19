// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// A change committed right after the initial snapshot was read, while the observation is still starting, is not in
/// that snapshot. The observation must still pick it up.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_a_change_commits_while_the_observation_starts(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    ISubject<IEnumerable<TestEntity>> _subject;
    ManualResetEventSlim _changeReceived;
    TestEntity _entity;
    bool _committedAfterTheSnapshot;
    bool _changeInTime;

    void Establish()
    {
        _entity = new TestEntity { Name = "Original", IsActive = true };
        SeedTestData(_entity);
        _changeReceived = new ManualResetEventSlim(false);
    }

    void Because()
    {
        // The change commits right after the initial snapshot read its rows.
        _commitAfterFirstRead.Arm(() =>
        {
            UpdateDirectlyInDatabase(_entity.Id, "Changed");
            _committedAfterTheSnapshot = true;
        });

        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(entities =>
        {
            if (entities.Any(e => e.Name == "Changed"))
            {
                _changeReceived.Set();
            }
        });

        _changeInTime = _changeReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_have_committed_the_change_after_the_initial_snapshot_was_read() => _committedAfterTheSnapshot.ShouldBeTrue();
    [Fact] void should_detect_the_change() => _changeInTime.ShouldBeTrue();

    void Destroy() => _subject?.OnCompleted();
}
