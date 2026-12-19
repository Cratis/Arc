// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Cratis.Arc.EntityFrameworkCore.SqlServer.Observe.for_DbSetObserveExtensions.given;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.SqlServer.Observe.for_SqlServerChangeNotifier;

/// <summary>
/// A SqlDependency fires once. When a commit fires the new dependency while its setup is still running, the
/// notifier must still arm a fresh dependency afterwards, or it never sees another change.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class when_a_change_fires_the_dependency_while_it_is_being_armed(SqlServerFixture fixture) : a_sql_server_observe_context(fixture)
{
    readonly SemaphoreSlim _changes = new(0);
    SqlServerChangeNotifier _notifier;
    TestEntity _entity;
    int _armings;
    bool _firedWhileArming;
    bool _laterChangeSeen;

    void Establish()
    {
        _entity = new TestEntity { Name = "Original", IsActive = true };
        SeedTestData(_entity);

        _notifier = new SqlServerChangeNotifier(
            GetConnectionString(),
            _serviceProvider.GetRequiredService<IServiceBrokerManager>(),
            _serviceProvider.GetRequiredService<ILogger<SqlServerChangeNotifier>>());

        // Only the first setup commits; it waits until that commit fired the dependency it just armed.
        _notifier.DependencyArmed = async () =>
        {
            if (Interlocked.Increment(ref _armings) == 1)
            {
                UpdateDirectlyInDatabase(_entity.Id, "DuringArming");
                _firedWhileArming = await _changes.WaitAsync(TimeSpan.FromSeconds(30));
            }
        };
    }

    async Task Because()
    {
        await _notifier.StartListening("TestEntities", "dbo", ["Id", "Name", "IsActive", "SortOrder"], () => _changes.Release());

        // Drain what the owed re-arm refreshes, then commit again: only an armed dependency (or its refresh) reports it.
        var drained = true;
        while (drained)
        {
            drained = await _changes.WaitAsync(TimeSpan.FromSeconds(2));
        }

        UpdateDirectlyInDatabase(_entity.Id, "AfterArming");
        _laterChangeSeen = await _changes.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact] void should_have_fired_the_dependency_while_it_was_being_armed() => _firedWhileArming.ShouldBeTrue();
    [Fact] void should_see_a_later_change() => _laterChangeSeen.ShouldBeTrue();

    async Task Destroy() => await _notifier.DisposeAsync();
}
