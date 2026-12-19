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
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    readonly SemaphoreSlim _handled = new(0);
    readonly SemaphoreSlim _rearmed = new(0);
    readonly SemaphoreSlim _changes = new(0);
    SqlServerChangeNotifier _notifier;
    TestEntity _entity;
    int _armings;
    bool _handledWhileArming;
    bool _rearmedAfterwards;
    bool _laterChangeSeen;

    void Establish()
    {
        _entity = new TestEntity { Name = "Original", IsActive = true };
        SeedTestData(_entity);

        _notifier = new SqlServerChangeNotifier(
            GetConnectionString(),
            _serviceProvider.GetRequiredService<IServiceBrokerManager>(),
            _serviceProvider.GetRequiredService<ILogger<SqlServerChangeNotifier>>())
        {
            DependencyChangeHandled = () => _handled.Release(),

            // The first setup commits and holds until the dependency it just armed has fired and its handler decided
            // about re-arming. Every later setup is a re-arm.
            DependencyArmed = async () =>
            {
                if (Interlocked.Increment(ref _armings) == 1)
                {
                    UpdateDirectlyInDatabase(_entity.Id, "DuringArming");
                    _handledWhileArming = await _handled.WaitAsync(_timeout);
                    return;
                }

                _rearmed.Release();
            }
        };
    }

    async Task Because()
    {
        await _notifier.StartListening("TestEntities", "dbo", ["Id", "Name", "IsActive", "SortOrder"], () => _changes.Release());
        _rearmedAfterwards = await _rearmed.WaitAsync(_timeout);

        // Only take changes reported after the re-arm, so the next one comes from the armed dependency or its refresh.
        while (_changes.CurrentCount > 0)
        {
            await _changes.WaitAsync(TimeSpan.Zero);
        }

        UpdateDirectlyInDatabase(_entity.Id, "AfterArming");
        _laterChangeSeen = await _changes.WaitAsync(_timeout);
    }

    [Fact] void should_have_handled_the_notification_while_the_dependency_was_being_armed() => _handledWhileArming.ShouldBeTrue();
    [Fact] void should_arm_a_new_dependency_afterwards() => _rearmedAfterwards.ShouldBeTrue();
    [Fact] void should_see_a_later_change() => _laterChangeSeen.ShouldBeTrue();

    async Task Destroy() => await _notifier.DisposeAsync();
}
