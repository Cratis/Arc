// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// Two external updates landing closer together than the notifier's debounce window must both reach the
/// subscriber. A leading-edge-only debounce drops the second notification outright, leaving the subscriber with
/// the first update applied and the second missing until some unrelated later change arrives.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_external_updates_occur_within_the_debounce_window(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _receivedUpdates;
    ManualResetEventSlim _initialReceived;
    ManualResetEventSlim _bothUpdatesReceived;
    TestEntity _firstEntity;
    TestEntity _secondEntity;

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

            _receivedUpdates.Add(list);

            if (!_initialReceived.IsSet)
            {
                _initialReceived.Set();
                return;
            }

            if (list.Exists(e => e.Name == "FirstUpdated") && list.Exists(e => e.Name == "SecondUpdated"))
            {
                _bothUpdatesReceived.Set();
            }
        });

        // Wait for initial data
        _initialReceived.Wait(TimeSpan.FromSeconds(10));

        LogInfo("Updating two rows close together, inside the notifier's debounce window...");
        UpdateDirectlyInDatabase(_firstEntity.Id, "FirstUpdated");

        // The gap between the two commits: inside the notifier's 50ms debounce window, reproducing the reported bug.
        Thread.Sleep(20);
        UpdateDirectlyInDatabase(_secondEntity.Id, "SecondUpdated");

        // Wait for a trailing re-query to pick up the second update after the debounce window elapses.
        _bothUpdatesReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_receive_initial_data() => _receivedUpdates.Count.ShouldBeGreaterThanOrEqual(1);
    [Fact] void should_detect_the_first_update() => _receivedUpdates[^1].ShouldContain(e => e.Name == "FirstUpdated");
    [Fact] void should_detect_the_second_update() => _receivedUpdates[^1].ShouldContain(e => e.Name == "SecondUpdated");
}
