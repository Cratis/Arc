// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.given;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.when_the_listener_connection_is_lost;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_comes_back(PostgreSqlFixture fixture) : a_database_with_change_notifiers(fixture)
{
    SignalCounter _signals;
    int _signalsBeforeLoss;

    async Task Establish()
    {
        _signals = new SignalCounter();
        await Listen(_signals);
        _signalsBeforeLoss = _signals.Count;
    }

    void Because()
    {
        Execute($"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{_databaseName}' AND application_name = '{ApplicationName}'");

        // The listener reconnects and signals every observation, since changes made while it was disconnected are lost.
        WaitFor(() => _signals.Count > _signalsBeforeLoss, TimeSpan.FromSeconds(30));
    }

    [Fact] void should_signal_the_observation_so_it_reads_again() => _signals.Count.ShouldBeGreaterThan(_signalsBeforeLoss);
}
