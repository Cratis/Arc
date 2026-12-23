// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// The PostgreSQL <c>LISTEN</c>/<c>NOTIFY</c> signal that tells observers a table changed.
/// </summary>
/// <remarks>
/// Every table sends its name on one channel, so a single listener connection per database serves every observation.
/// The payload is only the schema-qualified table name; observers re-read what they need and never parse a payload, so the
/// 8,000 byte payload limit does not matter.
/// </remarks>
public static class PostgreSqlChangeSignal
{
    /// <summary>
    /// The channel every table change is sent on.
    /// </summary>
    public const string Channel = "arc_table_change";

    /// <summary>
    /// The name of the trigger and trigger function Arc creates on an observed table.
    /// </summary>
    public const string TriggerName = "arc_notify_change";

    /// <summary>
    /// Gets the payload sent when the given table changes.
    /// </summary>
    /// <param name="schemaName">The schema of the table.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <returns>The payload.</returns>
    public static string Payload(string schemaName, string tableName) => $"{schemaName}.{tableName}";

    /// <summary>
    /// Sends a change signal for a table without a row trigger firing.
    /// </summary>
    /// <param name="connection">An open connection. When it is in a transaction, pass the transaction so the signal is sent on commit.</param>
    /// <param name="schemaName">The schema of the table that changed, or <see langword="null"/> for the connection's current schema.</param>
    /// <param name="tableName">The name of the table that changed.</param>
    /// <param name="transaction">The optional transaction to send the signal in.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <remarks>
    /// Use this when a table is swapped in by <c>ALTER TABLE ... RENAME</c>: the rename keeps the trigger on the table but
    /// fires nothing itself.
    /// </remarks>
    public static async Task Notify(DbConnection connection, string? schemaName, string tableName, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT pg_notify(@channel, COALESCE(CAST(@schema AS text), current_schema()) || '.' || @table)";
        AddParameter(command, "channel", Channel);
        AddParameter(command, "schema", schemaName);
        AddParameter(command, "table", tableName);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Makes sure the table sends a change signal when a statement inserts, updates, deletes or truncates its rows.
    /// </summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="schemaName">The schema of the table, or <see langword="null"/> for the connection's default schema.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="transaction">The optional transaction to create the trigger in.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    /// <remarks>
    /// It does nothing when the trigger exists. The trigger survives <c>ALTER TABLE ... RENAME</c>, and reports the name the
    /// table has when the statement runs. A trigger left by earlier versions, which sent a signal per row on a per table
    /// channel, is removed.
    /// </remarks>
#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - identifiers are quoted
    public static async Task EnsureTrigger(DbConnection connection, string? schemaName, string tableName, DbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        var qualifiedTable = Qualify(schemaName, tableName);
        var function = Qualify(schemaName, TriggerName);

        if (await TriggerExists(connection, transaction, qualifiedTable, TriggerName, cancellationToken))
        {
            return;
        }

        var createFunction = $"CREATE OR REPLACE FUNCTION {function}() RETURNS trigger AS $arc$ BEGIN PERFORM pg_notify('{Channel}', TG_TABLE_SCHEMA || '.' || TG_TABLE_NAME); RETURN NULL; END; $arc$ LANGUAGE plpgsql;";
        var createTrigger = $"CREATE TRIGGER {Quote(TriggerName)} AFTER INSERT OR UPDATE OR DELETE OR TRUNCATE ON {qualifiedTable} FOR EACH STATEMENT EXECUTE FUNCTION {function}();";

        try
        {
            await Execute(connection, transaction, createFunction, cancellationToken);
            await Execute(connection, transaction, createTrigger, cancellationToken);
        }
        catch (PostgresException ex) when (transaction is null && IsConcurrentCreation(ex))
        {
            // Another process created it concurrently.
            if (!await TriggerExists(connection, transaction, qualifiedTable, TriggerName, cancellationToken))
            {
                throw;
            }
        }

        var legacyTrigger = $"trigger_{(schemaName is not null ? $"{schemaName.ToLowerInvariant()}_" : string.Empty)}{tableName.ToLowerInvariant()}_notify";
        if (await TriggerExists(connection, transaction, qualifiedTable, legacyTrigger, cancellationToken))
        {
            await Execute(connection, transaction, $"DROP TRIGGER IF EXISTS {Quote(legacyTrigger)} ON {qualifiedTable};", cancellationToken);
        }
    }
#pragma warning restore CA2100

    static bool IsConcurrentCreation(PostgresException exception) =>
        string.Equals(exception.SqlState, PostgresErrorCodes.DuplicateObject, StringComparison.Ordinal)
        || string.Equals(exception.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal)
        || string.Equals(exception.SqlState, PostgresErrorCodes.InternalError, StringComparison.Ordinal);

    static async Task<bool> TriggerExists(DbConnection connection, DbTransaction? transaction, string qualifiedTable, string triggerName, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM pg_trigger WHERE tgname = @name AND tgrelid = to_regclass(@table) AND NOT tgisinternal)";
        AddParameter(command, "name", triggerName);
        AddParameter(command, "table", qualifiedTable);
        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - identifiers are quoted
    static async Task Execute(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
#pragma warning restore CA2100

    static void AddParameter(DbCommand command, string name, string? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = (object?)value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    static string Qualify(string? schemaName, string name) =>
        schemaName is not null ? $"{Quote(schemaName)}.{Quote(name)}" : Quote(name);

    static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
}
