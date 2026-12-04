// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Disposables;
using System.Reactive.Subjects;
using Cratis.Metrics;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Owns the reconnecting change stream for one resolved database.
/// </summary>
/// <param name="database">The database to watch.</param>
/// <param name="logger">The shared watch logger.</param>
/// <param name="token">The watcher lifetime.</param>
/// <param name="meter">The optional meter for shared watch changes.</param>
internal sealed class MongoDBDatabaseWatch(
    IMongoDatabase database,
    ILogger<MongoDBWatcher> logger,
    CancellationToken token,
    IMeter<MongoDBWatcher>? meter = null) : IObservable<ChangeStreamDocument<BsonDocument>>
{
    readonly Lock _openGate = new();
    readonly ConcurrentDictionary<CollectionNamespace, int> _observed = new();
    readonly Lock _observedGate = new();
    TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    TimeSpan _delay = TimeSpan.FromSeconds(1);
    BsonDocument? _resumeToken;
    bool _resynchronize;

    /// <summary>
    /// Gets the watched database.
    /// </summary>
    internal IMongoDatabase Database { get; } = database;

    /// <summary>
    /// Gets the serialized stream of changes and resynchronization notifications.
    /// </summary>
    internal ISubject<ChangeStreamDocument<BsonDocument>> Changes { get; } = Subject.Synchronize(new Subject<ChangeStreamDocument<BsonDocument>>());

    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<ChangeStreamDocument<BsonDocument>> observer) => Changes.Subscribe(observer);

    /// <summary>
    /// Determines whether a driver failure requires a new snapshot rather than resuming.
    /// </summary>
    /// <param name="error">The driver failure.</param>
    /// <returns>Whether the resume token must be discarded.</returns>
    internal static bool HasInvalidResumeToken(Exception error) => error is MongoCommandException command &&
        (command.Code is 286 or 260 or 280 ||
        string.Equals(command.CodeName, "ChangeStreamHistoryLost", StringComparison.Ordinal) ||
        string.Equals(command.CodeName, "InvalidResumeToken", StringComparison.Ordinal) ||
        string.Equals(command.CodeName, "ChangeStreamFatalError", StringComparison.Ordinal));

    /// <summary>
    /// Tracks the collections when the stream is a shared database watch.
    /// </summary>
    /// <param name="changes">The stream the observation subscribed to.</param>
    /// <param name="collections">The observed collection namespaces.</param>
    /// <returns>A registration that stops tracking the observation when disposed.</returns>
    internal static IDisposable TrackInterestIn(
        IObservable<ChangeStreamDocument<BsonDocument>> changes,
        IEnumerable<CollectionNamespace> collections) =>
        changes is MongoDBDatabaseWatch watch ? watch.TrackInterest(collections) : Disposable.Empty;

    /// <summary>
    /// Tracks the collections for the lifetime of an observation.
    /// </summary>
    /// <param name="collections">The observed collection namespaces.</param>
    /// <returns>A registration that stops tracking the observation when disposed.</returns>
    internal IDisposable TrackInterest(IEnumerable<CollectionNamespace> collections)
    {
        var namespaces = collections.ToArray();
        lock (_observedGate)
        {
            foreach (var collection in namespaces)
            {
                _observed[collection] = _observed.GetValueOrDefault(collection) + 1;
            }
        }

        return Disposable.Create(() => ReleaseInterest(namespaces));
    }

    /// <summary>
    /// Waits for the current connection to open before an observation reads its snapshot.
    /// </summary>
    /// <param name="cancellationToken">The observation lifetime.</param>
    /// <returns>A task that completes once the current cursor is open.</returns>
    internal Task WhenOpen(CancellationToken cancellationToken)
    {
        lock (_openGate)
        {
            return _opened.Task.WaitAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Watches until canceled, reopening and resynchronizing when necessary.
    /// </summary>
    /// <param name="databaseName">The database name for diagnostics.</param>
    /// <returns>The lifetime of the watch.</returns>
    internal async Task Run(string databaseName)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var options = new ChangeStreamOptions
                    {
                        FullDocument = ChangeStreamFullDocumentOption.UpdateLookup,
                        ResumeAfter = _resumeToken
                    };
                    var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<BsonDocument>>();
                    using var cursor = await Database.WatchAsync(pipeline, options, token);
                    lock (_openGate)
                    {
                        _opened.TrySetResult();
                    }
                    logger.StartedWatchingDatabase(databaseName);
                    if (_resynchronize)
                    {
                        // Reopen before asking for snapshots, so writes during the queries remain in the stream.
                        Publish(new ChangeStreamDocument<BsonDocument>(new BsonDocument("operationType", "invalidate"), BsonDocumentSerializer.Instance));
                        _resynchronize = false;
                    }

                    await ReadChanges(cursor);

                    logger.DatabaseWatchCompleted(databaseName);

                    // Invalidation and exhaustion both back off, so repeated invalidations cannot spin.
                    // An exhausted cursor is also a reconnect, not a reason to spin opening empty cursors.
                    _resynchronize = true;
                }
                catch (MongoCommandException ex) when (MongoDBChangeStreamSupport.IsMissing(ex))
                {
                    FailUnsupportedWatch(ex);
                    return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    logger.DatabaseWatchCancelled();
                    return;
                }
                catch (Exception ex)
                {
                    HandleRetry(ex, databaseName);
                }
                finally
                {
                    lock (_openGate)
                    {
                        if (_opened.Task.IsCompletedSuccessfully)
                        {
                            _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
                        }
                    }
                }

                logger.DatabaseWatchReconnecting(databaseName, _delay.TotalSeconds);
                await Task.Delay(_delay, token);
                _delay = TimeSpan.FromSeconds(Math.Min(_delay.TotalSeconds * 2, 60));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            logger.DatabaseWatchCancelled();
        }
        finally
        {
            lock (_openGate)
            {
                _opened.TrySetCanceled(token);
            }
            Changes.OnCompleted();
        }
    }

    void ReleaseInterest(CollectionNamespace[] collections)
    {
        lock (_observedGate)
        {
            foreach (var collection in collections)
            {
                var remaining = _observed[collection] - 1;
                if (remaining == 0)
                {
                    _observed.TryRemove(collection, out _);
                }
                else
                {
                    _observed[collection] = remaining;
                }
            }
        }
    }

    bool IsObserved(ChangeStreamDocument<BsonDocument> change) =>
        change.OperationType is ChangeStreamOperationType.Invalidate or ChangeStreamOperationType.DropDatabase ||
        (change.CollectionNamespace is not null && _observed.ContainsKey(change.CollectionNamespace)) ||
        (change.OperationType == ChangeStreamOperationType.Rename && change.RenameTo is not null && _observed.ContainsKey(change.RenameTo));

    async Task ReadChanges(IChangeStreamCursor<ChangeStreamDocument<BsonDocument>> cursor)
    {
        while (await cursor.MoveNextAsync(token))
        {
            foreach (var change in cursor.Current)
            {
                meter?.ChangeReceived(change.OperationType.ToString(), IsObserved(change));
                if (change.OperationType == ChangeStreamOperationType.Invalidate)
                {
                    _resumeToken = null;
                    return;
                }

                _resumeToken = change.ResumeToken;
                Publish(change);
                _delay = TimeSpan.FromSeconds(1);
            }
        }
    }

    void HandleRetry(Exception error, string databaseName)
    {
        if (HasInvalidResumeToken(error))
        {
            _resumeToken = null;
            _resynchronize = true;
            logger.DatabaseWatchResumeTokenReset(databaseName);
        }

        // Without a token, reopening cannot replay writes committed while disconnected.
        _resynchronize |= _resumeToken is null;
        logger.UnexpectedError(error);
    }

    void FailUnsupportedWatch(MongoCommandException error)
    {
        var failure = new MongoDBChangeStreamsNotSupported(error);
        lock (_openGate)
        {
            if (_opened.Task.IsCompleted)
            {
                _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            _opened.TrySetException(failure);
        }
        Changes.OnError(failure);
    }

    void Publish(ChangeStreamDocument<BsonDocument> change)
    {
        try
        {
            Changes.OnNext(change);
        }
        catch (Exception ex)
        {
            logger.UnexpectedError(ex);
        }
    }
}
