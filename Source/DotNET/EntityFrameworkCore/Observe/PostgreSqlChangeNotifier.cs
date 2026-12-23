// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// PostgreSQL implementation of <see cref="IDatabaseChangeNotifier"/> using LISTEN/NOTIFY.
/// </summary>
/// <param name="connectionString">The connection string to use.</param>
/// <param name="logger">The logger.</param>
/// <remarks>
/// Notifiers for the same connection string share one listener connection, so the number of connections held for
/// listening grows with the number of databases, not with the number of observations. The listener needs a direct
/// connection: a pooler in transaction mode, such as PgBouncer, does not support <c>LISTEN</c>.
/// </remarks>
public sealed class PostgreSqlChangeNotifier(string connectionString, ILogger<PostgreSqlChangeNotifier> logger) : IDatabaseChangeNotifier
{
    /// <summary>
    /// Debounce interval to prevent multiple notifications for rapid successive changes.
    /// </summary>
    static readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(50);

    TrailingEdgeDebouncer? _debouncer;
    IAsyncDisposable? _subscription;
    string _tableKey = "unknown";
    bool _disposed;

    /// <inheritdoc/>
    public async Task StartListening(string tableName, string? schemaName, IEnumerable<string> columnNames, Action onChanged, CancellationToken cancellationToken = default)
    {
        _tableKey = schemaName is not null ? PostgreSqlChangeSignal.Payload(schemaName, tableName) : tableName;
        _debouncer = new TrailingEdgeDebouncer(_debounceInterval, () => NotifyChanged(onChanged), ex => logger.PostgreSqlOnChangedCallbackError(_tableKey, ex));

        // Listening starts before the trigger exists, so a change made while the trigger is created is not missed.
        _subscription = await SharedPostgreSqlListener.Subscribe(connectionString, schemaName, tableName, _debouncer.Signal, logger, cancellationToken);
        await EnsureTriggerExists(tableName, schemaName, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task StopListening()
    {
        var subscription = Interlocked.Exchange(ref _subscription, null);
        if (subscription is not null)
        {
            await subscription.DisposeAsync();
        }

        _debouncer?.Dispose();
        _debouncer = null;

        logger.StoppedListeningPostgreSql(_tableKey);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await StopListening();
    }

    async Task EnsureTriggerExists(string tableName, string? schemaName, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await PostgreSqlChangeSignal.EnsureTrigger(connection, schemaName, tableName, null, cancellationToken);
            logger.CreatedPostgreSqlTrigger(PostgreSqlChangeSignal.TriggerName, tableName);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InsufficientPrivilege)
        {
            logger.PostgreSqlTriggerPermissionDenied(tableName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Continue without trigger - user may have set it up manually
            logger.PostgreSqlTriggerCreationFailed(tableName, ex);
        }
    }

    void NotifyChanged(Action onChanged)
    {
        try
        {
            logger.ReceivedPostgreSqlNotification(PostgreSqlChangeSignal.Channel, _tableKey);
            onChanged();
        }
        catch (Exception ex)
        {
            logger.PostgreSqlOnChangedCallbackError(_tableKey, ex);
        }
    }
}
