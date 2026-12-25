// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.given;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.when_the_table_is_swapped_by_a_rename;

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities

[Collection(PostgreSqlCollection.Name)]
public class and_the_new_table_changes(PostgreSqlFixture fixture) : a_database_with_change_notifiers(fixture)
{
    SignalCounter _signals;
    int _signalsAfterSwap;
    int _signalsAfterChange;

    async Task Establish()
    {
        _signals = new SignalCounter();
        await Listen(_signals);
    }

    async Task Because()
    {
        // The new table gets its trigger before it takes the name, as a replay does.
        await using (var connection = new NpgsqlConnection(GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await ExecuteIn(connection, transaction, "CREATE TABLE \"TestEntities_new\" (LIKE \"TestEntities\" INCLUDING ALL)");
            await PostgreSqlChangeSignal.EnsureTrigger(connection, null, "TestEntities_new", transaction);
            await ExecuteIn(connection, transaction, "ALTER TABLE \"TestEntities\" RENAME TO \"TestEntities_old\"");
            await ExecuteIn(connection, transaction, "ALTER TABLE \"TestEntities_new\" RENAME TO \"TestEntities\"");
            await PostgreSqlChangeSignal.Notify(connection, "public", "TestEntities", transaction);
            await transaction.CommitAsync();
        }

        WaitFor(() => _signals.Count > 0, TimeSpan.FromSeconds(10));
        _signalsAfterSwap = _signals.Count;

        Execute("INSERT INTO \"TestEntities\" (\"Name\", \"IsActive\", \"SortOrder\") VALUES ('a', true, 1)");
        WaitFor(() => _signals.Count > _signalsAfterSwap, TimeSpan.FromSeconds(10));
        _signalsAfterChange = _signals.Count;
    }

    [Fact] void should_signal_the_swap() => _signalsAfterSwap.ShouldBeGreaterThan(0);
    [Fact] void should_signal_changes_of_the_swapped_in_table() => _signalsAfterChange.ShouldBeGreaterThan(_signalsAfterSwap);

    static async Task ExecuteIn(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync();
    }
}
