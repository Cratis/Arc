// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Observe;
using Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_DbSetObserveExtensions.given;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Observe.for_PostgreSqlChangeNotifier.given;

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities

/// <summary>
/// A test database with change notifiers that count the signals they receive.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class a_database_with_change_notifiers(PostgreSqlFixture fixture) : a_postgresql_observe_context(fixture)
{
    protected const string ApplicationName = "arc-change-notifier-specs";
    protected const string Table = "TestEntities";

    protected string _connectionString;
    protected List<PostgreSqlChangeNotifier> _notifiers;

    void Establish()
    {
        // Without pooling, the only connections that stay open are the ones kept for listening.
        _connectionString = new NpgsqlConnectionStringBuilder(GetConnectionString())
        {
            Pooling = false,
            ApplicationName = ApplicationName
        }.ConnectionString;
        _notifiers = [];
    }

    async Task Destroy()
    {
        foreach (var notifier in _notifiers)
        {
            await notifier.DisposeAsync();
        }
    }

    /// <summary>
    /// Starts a notifier on a table, counting each signal it delivers.
    /// </summary>
    /// <param name="signals">The counter incremented for each signal.</param>
    /// <param name="table">The table to listen on.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected async Task Listen(SignalCounter signals, string table = Table)
    {
        var notifier = new PostgreSqlChangeNotifier(_connectionString, NullLogger<PostgreSqlChangeNotifier>.Instance);
        _notifiers.Add(notifier);
        await notifier.StartListening(table, null, [], signals.Increment);
    }

    /// <summary>
    /// Counts the connections the application holds on the test database.
    /// </summary>
    /// <returns>The number of connections.</returns>
    protected int CountListeningConnections()
    {
        using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM pg_stat_activity WHERE datname = @database AND application_name = @application";
        command.Parameters.AddWithValue("@database", _databaseName);
        command.Parameters.AddWithValue("@application", ApplicationName);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    /// <summary>
    /// Runs a statement on the test database.
    /// </summary>
    /// <param name="sql">The statement.</param>
    protected void Execute(string sql)
    {
        using var connection = new NpgsqlConnection(GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Waits until the condition holds.
    /// </summary>
    /// <param name="condition">The condition.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <returns><see langword="true"/> when the condition held in time.</returns>
    protected static bool WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(50);
        }

        return condition();
    }

    /// <summary>
    /// Counts signals delivered by a notifier.
    /// </summary>
    protected sealed class SignalCounter
    {
        int _count;

        /// <summary>
        /// Gets the number of signals received.
        /// </summary>
        public int Count => Volatile.Read(ref _count);

        /// <summary>
        /// Registers a signal.
        /// </summary>
        public void Increment() => Interlocked.Increment(ref _count);
    }
}
