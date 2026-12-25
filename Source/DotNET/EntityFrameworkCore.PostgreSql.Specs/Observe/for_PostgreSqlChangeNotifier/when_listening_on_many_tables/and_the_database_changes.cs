// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.given;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.when_listening_on_many_tables;

[Collection(PostgreSqlCollection.Name)]
public class and_the_database_changes(PostgreSqlFixture fixture) : a_database_with_change_notifiers(fixture)
{
    const int Observations = 6;

    SignalCounter[] _entities;
    SignalCounter _other;
    int _connectionsWhileListening;
    int _connectionsAfterStopping;

    async Task Establish()
    {
        Execute("CREATE TABLE \"Other\" (\"Id\" int)");
        _entities = [.. Enumerable.Range(0, Observations).Select(_ => new SignalCounter())];
        _other = new SignalCounter();

        foreach (var entities in _entities)
        {
            await Listen(entities);
        }

        await Listen(_other, "Other");
    }

    async Task Because()
    {
        _connectionsWhileListening = CountListeningConnections();

        Execute("INSERT INTO \"TestEntities\" (\"Name\", \"IsActive\", \"SortOrder\") VALUES ('a', true, 1)");
        WaitFor(() => _entities.All(_ => _.Count > 0), TimeSpan.FromSeconds(10));

        foreach (var notifier in _notifiers)
        {
            await notifier.DisposeAsync();
        }

        WaitFor(() => CountListeningConnections() == 0, TimeSpan.FromSeconds(10));
        _connectionsAfterStopping = CountListeningConnections();
    }

    [Fact] void should_use_one_connection_for_all_observations() => _connectionsWhileListening.ShouldEqual(1);
    [Fact] void should_signal_every_observation_of_the_changed_table() => _entities.All(_ => _.Count > 0).ShouldBeTrue();
    [Fact] void should_not_signal_observations_of_other_tables() => _other.Count.ShouldEqual(0);
    [Fact] void should_release_the_connection_with_the_last_observation() => _connectionsAfterStopping.ShouldEqual(0);
}
