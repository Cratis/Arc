// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using Npgsql;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// One <c>LISTEN</c> connection for a PostgreSQL database, shared by every observation of it and fanned out in process by table.
/// </summary>
/// <remarks>
/// A listener is created for the first subscription to a connection string and released with the last one. When the
/// connection is lost and re-established every subscription is signalled, since notifications are lost while disconnected.
/// </remarks>
sealed class SharedPostgreSqlListener : IAsyncDisposable
{
    static readonly TimeSpan _reconnectDelay = TimeSpan.FromSeconds(5);
    static readonly Lock _registryLock = new();
    static readonly Dictionary<string, SharedPostgreSqlListener> _listeners = [];

    readonly string _connectionString;
    readonly ILogger<PostgreSqlChangeNotifier> _logger;
    readonly Lock _subscriptionsLock = new();
    readonly Dictionary<string, List<Subscription>> _subscriptions = new(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim _startLock = new(1, 1);
    readonly CancellationTokenSource _stopping = new();

#pragma warning disable CA2213 // Disposed by CloseConnection
    NpgsqlConnection? _connection;
#pragma warning restore CA2213
    Task? _loop;
    string _defaultSchema = "public";
    int _references;

    SharedPostgreSqlListener(string connectionString, ILogger<PostgreSqlChangeNotifier> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Gets the number of listener connections currently held, across all databases.
    /// </summary>
    public static int Count
    {
        get
        {
            lock (_registryLock)
            {
                return _listeners.Count;
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();

        if (_loop is not null)
        {
            try
            {
                await _loop;
            }
            catch (OperationCanceledException)
            {
                // Expected when stopping.
            }
        }

        await CloseConnection();
        _stopping.Dispose();
        _startLock.Dispose();
    }

    /// <summary>
    /// Subscribes to changes of a table on the shared listener of a database, starting the listener when it is the first.
    /// </summary>
    /// <param name="connectionString">The connection string of the database.</param>
    /// <param name="schemaName">The schema of the table, or <see langword="null"/> for the connection's default schema.</param>
    /// <param name="tableName">The name of the table.</param>
    /// <param name="onChanged">Called when the table changed, and when the connection was re-established.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="cancellationToken">A cancellation token for starting the listener.</param>
    /// <returns>An <see cref="IAsyncDisposable"/> that ends the subscription and releases the listener with the last one.</returns>
    internal static async Task<IAsyncDisposable> Subscribe(
        string connectionString,
        string? schemaName,
        string tableName,
        Action onChanged,
        ILogger<PostgreSqlChangeNotifier> logger,
        CancellationToken cancellationToken)
    {
        SharedPostgreSqlListener listener;
        lock (_registryLock)
        {
            if (!_listeners.TryGetValue(connectionString, out listener!))
            {
                listener = new SharedPostgreSqlListener(connectionString, logger);
                _listeners[connectionString] = listener;
            }

            listener._references++;
        }

        try
        {
            await listener.EnsureStarted(cancellationToken);
        }
        catch
        {
            await Release(listener);
            throw;
        }

        var subscription = new Subscription(listener, listener.KeyOf(schemaName, tableName), onChanged);
        lock (listener._subscriptionsLock)
        {
            if (!listener._subscriptions.TryGetValue(subscription.Key, out var subscriptions))
            {
                listener._subscriptions[subscription.Key] = subscriptions = [];
            }

            subscriptions.Add(subscription);
        }

        return subscription;
    }

    static async Task Release(SharedPostgreSqlListener listener)
    {
        var last = false;
        lock (_registryLock)
        {
            listener._references--;
            if (listener._references == 0)
            {
                last = true;
                _listeners.Remove(listener._connectionString);
            }
        }

        if (last)
        {
            await listener.DisposeAsync();
        }
    }

    string KeyOf(string? schemaName, string tableName) => PostgreSqlChangeSignal.Payload(schemaName ?? _defaultSchema, tableName);

    async Task EnsureStarted(CancellationToken cancellationToken)
    {
        await _startLock.WaitAsync(cancellationToken);
        try
        {
            if (_loop is not null)
            {
                return;
            }

            await Connect(cancellationToken);
            _loop = Task.Run(() => Run(_stopping.Token), CancellationToken.None);
        }
        finally
        {
            _startLock.Release();
        }
    }

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - the channel is a constant
    async Task Connect(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            connection.Notification += OnNotification;

            await using (var listen = new NpgsqlCommand($"LISTEN {PostgreSqlChangeSignal.Channel}", connection))
            {
                await listen.ExecuteNonQueryAsync(cancellationToken);
            }

            await using var schema = new NpgsqlCommand("SELECT current_schema()", connection);
            if (await schema.ExecuteScalarAsync(cancellationToken) is string defaultSchema)
            {
                _defaultSchema = defaultSchema;
            }
        }
        catch
        {
            connection.Notification -= OnNotification;
            await connection.DisposeAsync();
            throw;
        }

        _connection = connection;
        _logger.StartedListeningPostgreSql(PostgreSqlChangeSignal.Channel);
    }
#pragma warning restore CA2100

    async Task CloseConnection()
    {
        var connection = Interlocked.Exchange(ref _connection, null);
        if (connection is null)
        {
            return;
        }

        connection.Notification -= OnNotification;
        try
        {
            await connection.DisposeAsync();
        }
        catch
        {
            // Ignore errors while closing a connection that may already be broken.
        }

        _logger.StoppedListeningPostgreSql(PostgreSqlChangeSignal.Channel);
    }

    async Task Run(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (_connection is null || _connection.State != System.Data.ConnectionState.Open)
                {
                    _logger.PostgreSqlReconnecting(PostgreSqlChangeSignal.Channel);
                    await CloseConnection();
                    await Connect(cancellationToken);

                    // Notifications are lost while disconnected, so every observation re-reads.
                    Signal(null);
                }

                await _connection!.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                _logger.PostgreSqlListenerError(ex);
                await CloseConnection();

                try
                {
                    await Task.Delay(_reconnectDelay, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    void OnNotification(object sender, NpgsqlNotificationEventArgs e)
    {
        if (e.Channel == PostgreSqlChangeSignal.Channel)
        {
            Signal(e.Payload);
        }
    }

    /// <summary>
    /// Signals the subscriptions of one table, or all of them when the key is null. Callbacks run on the thread pool so that
    /// a slow re-read never holds up the connection that every other observation of the database is waiting on.
    /// </summary>
    /// <param name="key">The key of the table, or <see langword="null"/> for every subscription.</param>
    void Signal(string? key)
    {
        Subscription[] targets;
        lock (_subscriptionsLock)
        {
            targets = key is null
                ? [.. _subscriptions.Values.SelectMany(_ => _)]
                : _subscriptions.TryGetValue(key, out var subscriptions) ? [.. subscriptions] : [];
        }

        foreach (var target in targets)
        {
            _ = ThreadPool.UnsafeQueueUserWorkItem(_ => target.Invoke(_logger), null);
        }
    }

    sealed class Subscription(SharedPostgreSqlListener listener, string key, Action onChanged) : IAsyncDisposable
    {
        int _disposed;

        public string Key => key;

        public void Invoke(ILogger<PostgreSqlChangeNotifier> logger)
        {
            if (Volatile.Read(ref _disposed) == 1)
            {
                return;
            }

            try
            {
                onChanged();
            }
            catch (Exception ex)
            {
                logger.PostgreSqlOnChangedCallbackError(key, ex);
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            lock (listener._subscriptionsLock)
            {
                if (listener._subscriptions.TryGetValue(key, out var subscriptions))
                {
                    subscriptions.Remove(this);
                    if (subscriptions.Count == 0)
                    {
                        listener._subscriptions.Remove(key);
                    }
                }
            }

            await Release(listener);
        }
    }
}
