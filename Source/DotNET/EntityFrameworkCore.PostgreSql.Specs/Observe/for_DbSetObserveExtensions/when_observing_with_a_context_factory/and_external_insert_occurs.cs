// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.when_observing_with_a_context_factory;

[Collection(PostgreSqlCollection.Name)]
public class and_external_insert_occurs(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    ISubject<IEnumerable<TestEntity>> _subject;
    List<IEnumerable<TestEntity>> _received;
    ManualResetEventSlim _initialReceived;
    ManualResetEventSlim _updateReceived;
    int _contextsCreated;

    void Establish()
    {
        SeedTestData(new TestEntity { Name = "InitialEntity", IsActive = true });

        _received = [];
        _initialReceived = new ManualResetEventSlim(false);
        _updateReceived = new ManualResetEventSlim(false);
    }

    void Because()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>().UseNpgsql(GetConnectionString()).Options;

        _subject = _dbContext.TestEntities.ObserveUsing(() =>
        {
            Interlocked.Increment(ref _contextsCreated);
            return new TestDbContext(options);
        });

        _subject.Subscribe(entities =>
        {
            var list = entities.ToList();
            _received.Add(list);
            if (!_initialReceived.IsSet)
            {
                _initialReceived.Set();
            }
            else if (list.Count > 1)
            {
                _updateReceived.Set();
            }
        });

        _initialReceived.Wait(TimeSpan.FromSeconds(10));
        InsertDirectlyIntoDatabase(new TestEntity { Name = "ExternalEntity", IsActive = true });
        _updateReceived.Wait(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_receive_the_initial_entity() => _received[0].ShouldContain(e => e.Name == "InitialEntity");
    [Fact] void should_receive_the_external_insert() => _received[^1].ShouldContain(e => e.Name == "ExternalEntity");
    [Fact] void should_create_a_context_for_each_read() => _contextsCreated.ShouldBeGreaterThanOrEqual(2);
}
