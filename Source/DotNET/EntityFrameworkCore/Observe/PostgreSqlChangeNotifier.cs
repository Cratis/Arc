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
public sealed class PostgreSqlChangeNotifier(string connectionString, ILogger<PostgreSqlChangeNotifier> logger) : IDatabaseChangeNotifier
{
    /// <summary>
    /// Debounce interval to prevent multiple notifications for rapid successive changes.
    /// </summary>
    static readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Delay before attempting to reconnect after a connection failure.
    /// </summary>
    static readonly TimeSpan _reconnectDelay = TimeSpan.FromSeconds(5);

    NpgsqlConnection? _connection;
    CancellationTokenSource? _listenerCts;
    Task? _listenerTask;
    string? _channelName;
    string? _tableName;
    string? _schemaName;
    Action? _onChanged;
    string _lastPayload = string.Empty;
    TrailingEdgeDebouncer? _debouncer;
    bool _triggerCreated;
    bool _disposed;

    /// <inheritdoc/>
#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - channel name is derived from table name from EF Core metadata
    public async Task StartListening(string tableName, string? schemaName, IEnumerable<string> columnNames, Action onChanged, CancellationToken cancellationToken = default)
    {
        _tableName = tableName;
        _schemaName = schemaName;
        _channelName = schemaName is not null
            ? $"table_change_{schemaName.ToLowerInvariant()}_{tableName.ToLowerInvariant()}"
            : $"table_change_{tableName.ToLowerInvariant()}";
        _onChanged = onChanged;
        _debouncer = new TrailingEdgeDebouncer(_debounceInterval, NotifyChanged, ex => logger.PostgreSqlOnChangedCallbackError(_channelName ?? "unknown", ex));

        await ConnectAndSubscribe(cancellationToken);

        // Start a background task to keep the connection alive and receive notifications
        _listenerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listenerTask = Task.Run(async () => await ListenLoop(_listenerCts.Token), _listenerCts.Token);
    }
#pragma warning restore CA2100

    /// <inheritdoc/>
#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - channel name is derived from table name from EF Core metadata
    public async Task StopListening()
    {
        if (_listenerCts is not null)
        {
            await _listenerCts.CancelAsync();
            _listenerCts.Dispose();
            _listenerCts = null;
        }

        if (_listenerTask is not null)
        {
            try
            {
                await _listenerTask;
            }
            catch (OperationCanceledException)
            {
                // Expected when stopping
            }
            _listenerTask = null;
        }

        await CleanupConnection();

        _debouncer?.Dispose();
        _debouncer = null;

        logger.StoppedListeningPostgreSql(_channelName ?? "unknown");
    }
#pragma warning restore CA2100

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

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - channel name is derived from table name from EF Core metadata
    async Task ConnectAndSubscribe(CancellationToken cancellationToken)
    {
        _connection = new NpgsqlConnection(connectionString);
        await _connection.OpenAsync(cancellationToken);

        // Try to create trigger and notification function (may fail due to permissions)
        if (!_triggerCreated)
        {
            try
            {
                await EnsureTriggerExists(_tableName!, cancellationToken);
                _triggerCreated = true;
            }
            catch (PostgresException ex) when (ex.SqlState == "42501")
            {
                // Insufficient privilege
                logger.PostgreSqlTriggerPermissionDenied(_tableName!);
            }
            catch (Exception ex)
            {
                // Continue without trigger - user may have set it up manually
                logger.PostgreSqlTriggerCreationFailed(_tableName!, ex);
            }
        }

        // Subscribe to notifications
        _connection.Notification += OnNotification;

        await using var cmd = new NpgsqlCommand($"LISTEN {_channelName}", _connection);
        await cmd.ExecuteNonQueryAsync(cancellationToken);

        logger.StartedListeningPostgreSql(_channelName!);
    }

    async Task CleanupConnection()
    {
        if (_connection is not null)
        {
            _connection.Notification -= OnNotification;
            if (_channelName is not null && _connection.State == System.Data.ConnectionState.Open)
            {
                try
                {
                    await using var cmd = new NpgsqlCommand($"UNLISTEN {_channelName}", _connection);
                    await cmd.ExecuteNonQueryAsync();
                }
                catch
                {
                    // Ignore errors during cleanup
                }
            }
            await _connection.CloseAsync();
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
#pragma warning restore CA2100

#pragma warning disable CA2100, MA0101, MA0136 // Review SQL queries for security vulnerabilities, Use raw string literal
    async Task EnsureTriggerExists(string tableName, CancellationToken cancellationToken)
    {
        var schemaPrefix = _schemaName is not null ? $"{_schemaName.ToLowerInvariant()}_" : string.Empty;
        var functionName = $"notify_{schemaPrefix}{tableName.ToLowerInvariant()}_changes";
        var triggerName = $"trigger_{schemaPrefix}{tableName.ToLowerInvariant()}_notify";
        var qualifiedTableName = _schemaName is not null
            ? $"\"{_schemaName}\".\"{tableName}\""
            : $"\"{tableName}\"";

        // Create the notification function
        var createFunctionSql = $"""
            CREATE OR REPLACE FUNCTION {functionName}()
            RETURNS TRIGGER AS $$
            BEGIN
                PERFORM pg_notify('{_channelName}', TG_OP);
                RETURN COALESCE(NEW, OLD);
            END;
            $$ LANGUAGE plpgsql;
            """;

        await using var createFunctionCmd = new NpgsqlCommand(createFunctionSql, _connection);
        await createFunctionCmd.ExecuteNonQueryAsync(cancellationToken);

        // Create the trigger (drop first to avoid duplicates)
        var dropTriggerSql = $"""
            DROP TRIGGER IF EXISTS {triggerName} ON {qualifiedTableName};
            """;

        await using var dropTriggerCmd = new NpgsqlCommand(dropTriggerSql, _connection);
        await dropTriggerCmd.ExecuteNonQueryAsync(cancellationToken);

        var createTriggerSql = $"""
            CREATE TRIGGER {triggerName}
            AFTER INSERT OR UPDATE OR DELETE ON {qualifiedTableName}
            FOR EACH ROW EXECUTE FUNCTION {functionName}();
            """;

        await using var createTriggerCmd = new NpgsqlCommand(createTriggerSql, _connection);
        await createTriggerCmd.ExecuteNonQueryAsync(cancellationToken);

        logger.CreatedPostgreSqlTrigger(triggerName, tableName);
    }
#pragma warning restore CA2100, MA0101, MA0136

    async Task ListenLoop(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && !_disposed)
        {
            try
            {
                if (_connection is null || _connection.State != System.Data.ConnectionState.Open)
                {
                    // Attempt to reconnect
                    logger.PostgreSqlReconnecting(_channelName ?? "unknown");
                    await CleanupConnection();
                    await Task.Delay(_reconnectDelay, cancellationToken);
                    await ConnectAndSubscribe(cancellationToken);
                }

                await _connection!.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (NpgsqlException ex)
            {
                // If we're disposing, cancelled, or the connection is already broken,
                // this is expected shutdown behavior - don't log as error
                if (_disposed || cancellationToken.IsCancellationRequested ||
                    _connection is null || _connection.State != System.Data.ConnectionState.Open)
                {
                    break;
                }

                logger.PostgreSqlListenerError(ex);

                // Will attempt to reconnect on next iteration
                try
                {
                    await Task.Delay(_reconnectDelay, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
            catch (Exception ex)
            {
                // If we're disposing, cancelled, or connection is broken, don't log as error
                if (_disposed || cancellationToken.IsCancellationRequested ||
                    _connection is null || _connection.State != System.Data.ConnectionState.Open)
                {
                    break;
                }

                logger.PostgreSqlListenerError(ex);
                break;
            }
        }
    }

    void OnNotification(object sender, NpgsqlNotificationEventArgs e)
    {
        if (e.Channel != _channelName)
        {
            return;
        }

        // Debounce rapid-fire notifications, but never drop one outright: a notification inside the window
        // still guarantees one trailing re-query once the window elapses.
        _lastPayload = e.Payload;
        _debouncer?.Signal();
    }

    void NotifyChanged()
    {
        try
        {
            logger.ReceivedPostgreSqlNotification(_channelName ?? "unknown", _lastPayload);
            _onChanged?.Invoke();
        }
        catch (Exception ex)
        {
            logger.PostgreSqlOnChangedCallbackError(_channelName ?? "unknown", ex);
        }
    }
}
