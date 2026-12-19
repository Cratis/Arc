// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.SqlServer.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.SqlServer.Observe.for_DbSetObserveExtensions.when_observing;

/// <summary>
/// A SqlDependency fires once. A change committed after the re-query for the first change read its rows, but before
/// the next dependency is armed, has no dependency to signal it. The observation must still pick it up.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class and_a_change_commits_before_the_dependency_is_rearmed(SqlServerFixture fixture) : a_sql_server_observe_context(fixture)
{
    readonly object _gate = new();
    ISubject<IEnumerable<TestEntity>> _subject;
    List<List<TestEntity>> _received;
    ManualResetEventSlim _initialReceived;
    ManualResetEventSlim _bothReceived;
    TestEntity _first;
    TestEntity _second;
    bool _initialInTime;
    bool _bothInTime;

    void Establish()
    {
        _first = new TestEntity { Name = "First", IsActive = true };
        _second = new TestEntity { Name = "Second", IsActive = true };
        SeedTestData(_first, _second);

        _received = [];
        _initialReceived = new ManualResetEventSlim(false);
        _bothReceived = new ManualResetEventSlim(false);
    }

    void Because()
    {
        _subject = _dbContext.TestEntities.Observe();
        _subject.Subscribe(entities =>
        {
            var list = entities.ToList();
            lock (_gate)
            {
                _received.Add(list);
            }

            _initialReceived.Set();
            if (list.Exists(e => e.Name == "FirstUpdated") && list.Exists(e => e.Name == "SecondUpdated"))
            {
                _bothReceived.Set();
            }
        });

        _initialInTime = _initialReceived.Wait(TimeSpan.FromSeconds(30));

        // The second change commits inside the re-query for the first one, after its rows were read.
        _commitAfterFirstRead.Arm(() => UpdateDirectlyInDatabase(_second.Id, "SecondUpdated"));
        UpdateDirectlyInDatabase(_first.Id, "FirstUpdated");

        _bothInTime = _bothReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_receive_the_initial_snapshot() => _initialInTime.ShouldBeTrue();
    [Fact] void should_have_emitted_a_snapshot_read_before_the_second_commit() => Received().Exists(list => list.Exists(e => e.Name == "FirstUpdated") && !list.Exists(e => e.Name == "SecondUpdated")).ShouldBeTrue();
    [Fact] void should_detect_the_change_committed_before_rearming() => _bothInTime.ShouldBeTrue();

    void Destroy() => _subject?.OnCompleted();

    List<List<TestEntity>> Received()
    {
        lock (_gate)
        {
            return [.. _received];
        }
    }
}
