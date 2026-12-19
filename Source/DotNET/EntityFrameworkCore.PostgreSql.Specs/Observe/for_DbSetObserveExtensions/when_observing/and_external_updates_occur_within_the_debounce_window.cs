// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// Two external updates landing closer together than the notifier's debounce window must both reach the
/// subscriber. The second update commits inside the re-query for the first one, after its rows were read, so the
/// first snapshot can never already hold both. A leading-edge-only debounce drops the second notification outright,
/// leaving the subscriber with the first update applied and the second missing until some unrelated later change.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_external_updates_occur_within_the_debounce_window(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<List<TestEntity>> _receivedUpdates;
    ManualResetEventSlim _initialReceived;
    ManualResetEventSlim _bothUpdatesReceived;
    TestEntity _firstEntity;
    TestEntity _secondEntity;
    bool _initialInTime;
    bool _bothInTime;

    void Establish()
    {
        _firstEntity = new TestEntity { Name = "First", IsActive = false };
        _secondEntity = new TestEntity { Name = "Second", IsActive = false };
        SeedTestData(_firstEntity, _secondEntity);

        _receivedUpdates = [];
        _initialReceived = new ManualResetEventSlim(false);
        _bothUpdatesReceived = new ManualResetEventSlim(false);
    }

    void Because()
    {
        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(entities =>
        {
            var list = entities.ToList();
            if (list.Count == 0)
            {
                return;
            }

            lock (_gate)
            {
                _receivedUpdates.Add(list);
            }

            _initialReceived.Set();
            if (list.Exists(e => e.Name == "FirstUpdated") && list.Exists(e => e.Name == "SecondUpdated"))
            {
                _bothUpdatesReceived.Set();
            }
        });

        _initialInTime = _initialReceived.Wait(TimeSpan.FromSeconds(30));

        LogInfo("Committing the second update inside the re-query for the first one...");
        _commitAfterFirstRead.Arm(() => UpdateDirectlyInDatabase(_secondEntity.Id, "SecondUpdated"));
        UpdateDirectlyInDatabase(_firstEntity.Id, "FirstUpdated");

        // A trailing re-query picks up the second update once the debounce window elapses.
        _bothInTime = _bothUpdatesReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_receive_initial_data() => _initialInTime.ShouldBeTrue();
    [Fact] void should_have_emitted_a_snapshot_read_before_the_second_commit() => Received().Exists(list => list.Exists(e => e.Name == "FirstUpdated") && !list.Exists(e => e.Name == "SecondUpdated")).ShouldBeTrue();
    [Fact] void should_receive_both_updates() => _bothInTime.ShouldBeTrue();
    [Fact] void should_detect_the_first_update() => Received()[^1].ShouldContain(e => e.Name == "FirstUpdated");
    [Fact] void should_detect_the_second_update() => Received()[^1].ShouldContain(e => e.Name == "SecondUpdated");

    void Cleanup() => _subject?.OnCompleted();

    List<List<TestEntity>> Received()
    {
        lock (_gate)
        {
            return [.. _receivedUpdates];
        }
    }
}
