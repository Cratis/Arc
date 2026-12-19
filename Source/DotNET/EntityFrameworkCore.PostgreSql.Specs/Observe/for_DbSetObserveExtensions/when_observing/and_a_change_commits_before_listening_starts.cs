// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// The initial snapshot is read before the observation listens for database changes. A change committed in between
/// raises no notification. The observation must still pick it up.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_a_change_commits_before_listening_starts(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<List<TestEntity>> _received;
    ManualResetEventSlim _changeReceived;
    TestEntity _entity;
    bool _changeInTime;

    void Establish()
    {
        _entity = new TestEntity { Name = "Original", IsActive = true };
        SeedTestData(_entity);

        _received = [];
        _changeReceived = new ManualResetEventSlim(false);
    }

    void Because()
    {
        // The change commits right after the initial snapshot read its rows.
        _commitAfterFirstRead.Arm(() => UpdateDirectlyInDatabase(_entity.Id, "Changed"));

        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(entities =>
        {
            var list = entities.ToList();
            lock (_gate)
            {
                _received.Add(list);
            }

            if (list.Exists(e => e.Name == "Changed"))
            {
                _changeReceived.Set();
            }
        });

        _changeInTime = _changeReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_have_read_the_initial_snapshot_before_the_change() => Received()[0].ShouldContain(e => e.Name == "Original");
    [Fact] void should_detect_the_change_committed_before_listening() => _changeInTime.ShouldBeTrue();

    void Cleanup() => _subject?.OnCompleted();

    List<List<TestEntity>> Received()
    {
        lock (_gate)
        {
            return [.. _received];
        }
    }
}
