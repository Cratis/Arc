// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// SQL Server implementation of <see cref="IDatabaseChangeNotifier"/> using SqlDependency.
/// </summary>
/// <param name="connectionString">The connection string to use.</param>
/// <param name="serviceBrokerManager">The Service Broker manager.</param>
/// <param name="logger">The logger.</param>
[SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "The connection, command, debouncer and cancellation source are disposed by the teardown that DisposeAsync starts.")]
public sealed class SqlServerChangeNotifier(string connectionString, IServiceBrokerManager serviceBrokerManager, ILogger<SqlServerChangeNotifier> logger) : IDatabaseChangeNotifier
{
    /// <summary>
    /// Delay before re-subscribing after receiving a notification to prevent spin.
    /// </summary>
    static readonly TimeSpan _resubscribeDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Debounce interval to prevent multiple notifications for rapid successive changes.
    /// </summary>
    static readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(50);

    readonly Lock _subscriptionLock = new();
    readonly Func<string, bool> _startDependency = SqlDependency.Start;
    readonly Func<string, bool> _stopDependency = SqlDependency.Stop;

    SqlConnection? _connection;
    SqlCommand? _command;
    SqlDependency? _dependency;
    string? _tableName;
    string? _schemaName;
    string? _columnList;
    Action? _onChanged;
    CancellationTokenSource? _internalCancellationTokenSource;
    TrailingEdgeDebouncer? _debouncer;
    TaskCompletionSource? _setupCompleted;
    Task? _teardown;
    int _listenerReferences;
    int _callbackThreadId;
    bool _rearmOwed;
    volatile bool _disposed;
    int _consecutiveFailures;

    /// <summary>
    /// Initializes a notifier with replacements for SQL dependency listener registration.
    /// </summary>
    /// <param name="connectionString">The connection string to use.</param>
    /// <param name="serviceBrokerManager">The Service Broker manager.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="startDependency">Starts or takes a reference to the dependency listener.</param>
    /// <param name="stopDependency">Releases a reference to the dependency listener.</param>
    internal SqlServerChangeNotifier(
        string connectionString,
        IServiceBrokerManager serviceBrokerManager,
        ILogger<SqlServerChangeNotifier> logger,
        Func<string, bool> startDependency,
        Func<string, bool> stopDependency)
        : this(connectionString, serviceBrokerManager, logger)
    {
        _startDependency = startDependency;
        _stopDependency = stopDependency;
    }

    /// <summary>
    /// Gets or sets a callback that runs once a new dependency is armed, while its setup is still in progress.
    /// Lets specs commit a change inside that window.
    /// </summary>
    internal Func<Task>? DependencyArmed { get; set; }

    /// <summary>
    /// Gets or sets a callback that runs once a dependency notification has been handled, including the re-arm decision.
    /// Lets specs wait for that decision.
    /// </summary>
    internal Action? DependencyChangeHandled { get; set; }

    /// <summary>
    /// Gets or sets a replacement for SQL dependency setup that can raise notifications without a SQL Server.
    /// </summary>
    internal Func<Action<SqlNotificationEventArgs>, CancellationToken, Task>? DependencySetup { get; set; }

    /// <inheritdoc/>
    public async Task StartListening(string tableName, string? schemaName, IEnumerable<string> columnNames, Action onChanged, CancellationToken cancellationToken = default)
    {
        var columnList = string.Join(", ", columnNames.Select(c => $"[{c}]"));
        CancellationToken setupToken;
        lock (_subscriptionLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_setupCompleted is not null)
            {
                throw new InvalidOperationException("A SQL Server dependency setup is already in progress.");
            }

            if (_teardown is { IsCompleted: false })
            {
                throw new InvalidOperationException("The SQL Server dependency listener is still stopping.");
            }

            _teardown = null;
            _tableName = tableName;
            _schemaName = schemaName;
            _columnList = columnList;
            _onChanged = onChanged;
            _internalCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            setupToken = _internalCancellationTokenSource.Token;
            _debouncer = new TrailingEdgeDebouncer(_debounceInterval, NotifyChanged, logger.OnChangedCallbackError);
            _setupCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        await RunSetup(starting: true, setupToken);
        logger.StartedListeningSqlServer(tableName);
    }

    /// <inheritdoc/>
    public Task StopListening() => BeginTeardown(dispose: false);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => new(BeginTeardown(dispose: true));

    Task BeginTeardown(bool dispose)
    {
        lock (_subscriptionLock)
        {
            _disposed |= dispose;
            if (_teardown is null)
            {
                // CancelAsync marks the token cancelled before returning, closing admission to new re-arms.
                var cancel = _internalCancellationTokenSource?.CancelAsync();
                var setup = _setupCompleted?.Task;
                _teardown = Task.Run(() => Teardown(cancel, setup));
            }

            // Setup or debouncer disposal may be waiting for this callback to return. Only the callback
            // itself skips the wait; any other caller joins the same teardown.
            return _callbackThreadId == Environment.CurrentManagedThreadId ? Task.CompletedTask : _teardown;
        }
    }

    async Task Teardown(Task? cancel, Task? setup)
    {
        try
        {
            if (cancel is not null)
            {
                await cancel;
            }
        }
        catch (AggregateException ex)
        {
            logger.SqlServerCancellationCallbackError(ex);
        }
        finally
        {
            if (setup is not null)
            {
                await setup;
            }

            await ReleaseResources();
        }
    }

    async Task ReleaseResources()
    {
        if (_dependency is not null)
        {
            _dependency.OnChange -= OnDependencyChange;
            _dependency = null;
        }

        while (_listenerReferences > 0)
        {
            _listenerReferences--;
            try
            {
                _stopDependency(connectionString);
            }
            catch
            {
                // Ignore errors during cleanup
            }
        }

        if (_command is not null)
        {
            try
            {
                await _command.DisposeAsync();
            }
            catch
            {
                // Ignore errors during cleanup
            }
            finally
            {
                _command = null;
            }
        }

        if (_connection is not null)
        {
            try
            {
                await _connection.CloseAsync();
                await _connection.DisposeAsync();
            }
            catch
            {
                // Ignore errors during cleanup
            }
            finally
            {
                _connection = null;
            }
        }

        _debouncer?.Dispose();
        _debouncer = null;
        _internalCancellationTokenSource?.Dispose();
        _internalCancellationTokenSource = null;

        logger.StoppedListeningSqlServer(_tableName ?? "unknown");
    }

    async Task StartDependencyListener(CancellationToken cancellationToken)
    {
        // Ensure Service Broker is enabled
        await serviceBrokerManager.EnsureEnabled(connectionString, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        // Use the same connection string for Start, Stop and SqlConnection. A successful Start takes a
        // reference even when it returns false to indicate that a compatible listener already exists.
        _startDependency(connectionString);
        _listenerReferences++;

        // Give SqlDependency time to initialize Service Broker infrastructure
        await Task.Delay(100, cancellationToken);
    }

    async Task RunSetup(bool starting, CancellationToken cancellationToken)
    {
        var armed = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (starting)
            {
                await StartDependencyListener(cancellationToken);
            }

            if (DependencySetup is { } setup)
            {
                await setup(HandleDependencyChange, cancellationToken);
            }
            else
            {
                await SetupDependency(cancellationToken);
            }

            armed = true;
        }
        finally
        {
            CompleteSetup(armed, cancellationToken);
        }

        // A commit between the previous dependency firing and this one being armed has no dependency to signal it.
        // Refresh outside setup so a callback can stop listening without waiting for its own re-arm.
        if (!starting && !cancellationToken.IsCancellationRequested)
        {
            _debouncer?.Signal();
        }
    }

    void CompleteSetup(bool armed, CancellationToken cancellationToken)
    {
        lock (_subscriptionLock)
        {
            // The signal tracks when setup releases its resources, independently of whether it succeeded.
            _setupCompleted?.SetResult();
            _setupCompleted = null;
            if (_rearmOwed && armed)
            {
                ScheduleRearm(cancellationToken);
            }

            _rearmOwed = false;
        }
    }

    Task Rearm(CancellationToken cancellationToken)
    {
        lock (_subscriptionLock)
        {
            if (_disposed || cancellationToken.IsCancellationRequested)
            {
                return Task.CompletedTask;
            }

            if (_setupCompleted is not null)
            {
                _rearmOwed = true;
                return Task.CompletedTask;
            }

            _setupCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        return RunSetup(starting: false, cancellationToken);
    }

#pragma warning disable CA2100 // Review SQL queries for security vulnerabilities - table name comes from EF Core metadata
    async Task SetupDependency(CancellationToken effectiveCancellationToken)
    {
        try
        {
            // Clean up previous dependency and command
            if (_dependency is not null)
            {
                _dependency.OnChange -= OnDependencyChange;
                _dependency = null;
            }

            if (_command is not null)
            {
                try
                {
                    await _command.DisposeAsync();
                }
                catch
                {
                    // Ignore cleanup errors
                }
                _command = null;
            }

            // Create new connection if needed (don't reuse/dispose existing one during re-subscription)
            if (_connection is null || _connection.State != System.Data.ConnectionState.Open)
            {
                // Only dispose if we're creating a new one
                if (_connection is not null)
                {
                    try
                    {
                        await _connection.DisposeAsync();
                    }
                    catch
                    {
                        // Ignore cleanup errors
                    }
                }

                _connection = new SqlConnection(connectionString);
                await _connection.OpenAsync(effectiveCancellationToken);

                // Set the required SET options for SqlDependency on the CONNECTION
                // These are REQUIRED by SQL Server Query Notifications and must be set BEFORE creating the SqlCommand
                const string setOptions = "SET ARITHABORT ON; " +
                                          "SET CONCAT_NULL_YIELDS_NULL ON; " +
                                          "SET QUOTED_IDENTIFIER ON; " +
                                          "SET ANSI_NULLS ON; " +
                                          "SET ANSI_PADDING ON; " +
                                          "SET ANSI_WARNINGS ON; " +
                                          "SET NUMERIC_ROUNDABORT OFF;";

                await using var setCommand = new SqlCommand(setOptions, _connection);
                await setCommand.ExecuteNonQueryAsync(effectiveCancellationToken);
            }

            // SqlDependency requires a specific query format
            // Must use two-part name (schema.table) and specific columns (no *)
            // We select all columns to ensure notifications are received for any column change
            // Adding WHERE 1=1 helps ensure SqlDependency can track changes properly
            var effectiveSchema = _schemaName ?? "dbo";
            var sql = $"SELECT {_columnList} FROM [{effectiveSchema}].[{_tableName}] WHERE 1=1";

            // IMPORTANT: Do NOT use 'await using' - the command must stay alive for SqlDependency!
            // SqlDependency holds a weak reference and needs the command to exist
            _command = new SqlCommand(sql, _connection) { CommandTimeout = 30 };

            logger.SqlServerSettingUpDependency(_tableName ?? "unknown", sql);

            _dependency = new SqlDependency(_command);
            _dependency.OnChange += OnDependencyChange;

            logger.SqlServerDependencyCreated(_dependency.Id, _dependency.HasChanges);

            // Execute the query to register the dependency
            // Do NOT use 'await using' - it will dispose the connection!
            // SqlDependency requires the connection to stay open to receive notifications
#pragma warning disable RCS1261 // Resource can be disposed asynchronously
#pragma warning disable MA0042 // Prefer using 'await using'
            var reader = await _command.ExecuteReaderAsync(effectiveCancellationToken);
            try
            {
                // Read all data to complete the registration
                while (await reader.ReadAsync(effectiveCancellationToken))
                {
                    // Just reading to register the dependency
                }
            }
            finally
            {
                // Manually dispose reader but NOT the connection
                await reader.DisposeAsync();
            }
#pragma warning restore MA0042, RCS1261

            if (DependencyArmed is not null)
            {
                await DependencyArmed();
            }

            // Reset failure counter on success
            _consecutiveFailures = 0;
            logger.SqlServerDependencySetupSuccess(_tableName ?? "unknown");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !effectiveCancellationToken.IsCancellationRequested)
        {
            _consecutiveFailures++;
            logger.SqlServerDependencySetupFailed(_tableName ?? "unknown", ex, _consecutiveFailures);

            // If we're having repeated failures, increase the retry delay
            if (!effectiveCancellationToken.IsCancellationRequested && !_disposed)
            {
                var retryDelay = TimeSpan.FromMilliseconds(Math.Min(5000, 500 * _consecutiveFailures));
                _ = Task.Run(
                    async () =>
                    {
                        try
                        {
                            await Task.Delay(retryDelay, effectiveCancellationToken);
                            await Rearm(effectiveCancellationToken);
                        }
                        catch
                        {
                            // Ignore retry errors
                        }
                    },
                    effectiveCancellationToken);
            }
            throw;
        }
    }
#pragma warning restore CA2100

    void OnDependencyChange(object sender, SqlNotificationEventArgs e)
    {
        try
        {
            HandleDependencyChange(e);
        }
        finally
        {
            DependencyChangeHandled?.Invoke();
        }
    }

    void HandleDependencyChange(SqlNotificationEventArgs e)
    {
        logger.ReceivedSqlServerNotification(e.Type.ToString(), e.Info.ToString(), e.Source.ToString());

        // Check for errors in the notification
        if (e.Info == SqlNotificationInfo.Error)
        {
            logger.SqlServerNotificationError(e.Type.ToString(), e.Info.ToString(), e.Source.ToString());
        }

        // Also check for invalid notifications that indicate SqlDependency couldn't subscribe properly
        else if (e.Info == SqlNotificationInfo.Invalid)
        {
            logger.SqlServerNotificationInvalid(e.Type.ToString(), e.Info.ToString(), e.Source.ToString());
        }

        // Notify on actual data changes
        // SqlDependency returns Unknown/Truncate most often for data changes, not specific Insert/Update/Delete
        // So we use permissive filtering: exclude only error/config notifications, accept everything else
        var isDataChange = e.Type == SqlNotificationType.Change &&
                          e.Info != SqlNotificationInfo.Error &&
                          e.Info != SqlNotificationInfo.Invalid &&
                          e.Info != SqlNotificationInfo.Options &&
                          e.Info != SqlNotificationInfo.Isolation &&
                          e.Info != SqlNotificationInfo.Query &&
                          e.Info != SqlNotificationInfo.Resource &&
                          e.Info != SqlNotificationInfo.Restart &&
                          e.Info != SqlNotificationInfo.TemplateLimit &&
                          e.Info != SqlNotificationInfo.Merge;

        if (isDataChange)
        {
            // Debounce rapid-fire notifications, but never drop one outright: a notification inside the window
            // still guarantees one trailing re-query once the window elapses.
            _debouncer?.Signal();
        }

        lock (_subscriptionLock)
        {
            if (_disposed || _teardown is not null || _internalCancellationTokenSource is not { IsCancellationRequested: false } source)
            {
                return;
            }

            // SqlDependency is one-shot. If it fires during setup, hand the re-arm back to that setup.
            if (_setupCompleted is not null)
            {
                _rearmOwed = true;
                return;
            }

            ScheduleRearm(source.Token);
        }
    }

    void ScheduleRearm(CancellationToken effectiveCancellationToken)
    {
        if (effectiveCancellationToken.IsCancellationRequested || _disposed)
        {
            return;
        }

        _ = Task.Run(
            async () =>
            {
                try
                {
                    // Add delay before re-subscribing to prevent spin
                    await Task.Delay(_resubscribeDelay, effectiveCancellationToken);
                    await Rearm(effectiveCancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // Expected when stopping
                }
                catch (Exception ex)
                {
                    logger.SqlServerResubscribeError(ex);
                }
            },
            effectiveCancellationToken);
    }

    void NotifyChanged()
    {
        if (_disposed || _internalCancellationTokenSource is not { IsCancellationRequested: false })
        {
            return;
        }

        var previousThreadId = _callbackThreadId;
        _callbackThreadId = Environment.CurrentManagedThreadId;
        try
        {
            _onChanged?.Invoke();
        }
        catch (Exception ex)
        {
            logger.OnChangedCallbackError(ex);
        }
        finally
        {
            _callbackThreadId = previousThreadId;
        }
    }
}
