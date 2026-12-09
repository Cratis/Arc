// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Events;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Tracks MongoDB client activity across clusters that report the same server tag.
/// </summary>
internal sealed class MongoDBClientInstrumentation
{
    readonly IMeterScope<IMongoClient> _scope;
    readonly IMeterScope<MongoDBClientFactory>? _alignedScope;
    readonly Lock _gate = new();
    readonly HashSet<ConnectionId> _openConnections = [];
    int _pooledConnections;
    int _checkedOutConnections;
    int _commands;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDBClientInstrumentation"/> class.
    /// </summary>
    /// <param name="scope">The legacy metric scope for the server.</param>
    /// <param name="alignedScope">The aligned metric scope for the server.</param>
    internal MongoDBClientInstrumentation(IMeterScope<IMongoClient> scope, IMeterScope<MongoDBClientFactory>? alignedScope)
    {
        _scope = scope;
        _alignedScope = alignedScope;
        RecordOpenConnections();
        UpdatePooledConnections(0);
        UpdateCheckedOutConnections(0);
        UpdateCommands(0);
    }

    /// <summary>
    /// Subscribes the cluster to client metrics.
    /// </summary>
    /// <param name="builder">The cluster builder.</param>
    internal void Subscribe(ClusterBuilder builder) => builder
        .Subscribe<ConnectionOpenedEvent>(@event => ConnectionOpened(@event.ConnectionId))
        .Subscribe<ConnectionClosedEvent>(@event => ConnectionClosed(@event.ConnectionId))
        .Subscribe<ConnectionOpeningFailedEvent>(_ =>
        {
            _scope.FailedConnections();
            _alignedScope?.FailedConnections();
        })
        .Subscribe<ConnectionPoolAddedConnectionEvent>(_ => UpdatePooledConnections(1))
        .Subscribe<ConnectionPoolRemovedConnectionEvent>(_ => UpdatePooledConnections(-1))
        .Subscribe<ConnectionPoolCheckedOutConnectionEvent>(_ => UpdateCheckedOutConnections(1))
        .Subscribe<ConnectionPoolCheckedInConnectionEvent>(_ => UpdateCheckedOutConnections(-1))
        .Subscribe<CommandStartedEvent>(_ =>
        {
            UpdateCommands(1);
            _scope.AggregatedCommands();
            _alignedScope?.AggregatedCommands();
        })
        .Subscribe<CommandSucceededEvent>(_ => UpdateCommands(-1))
        .Subscribe<CommandFailedEvent>(_ => UpdateCommands(-1));

    void ConnectionOpened(ConnectionId connection)
    {
        lock (_gate)
        {
            _openConnections.Add(connection);
            RecordOpenConnections();
        }
    }

    void ConnectionClosed(ConnectionId connection)
    {
        lock (_gate)
        {
            // The driver can close a connection that never opened. Do not subtract it from other clients' connections.
            if (_openConnections.Remove(connection))
            {
                RecordOpenConnections();
            }
        }
    }

    void RecordOpenConnections()
    {
        _scope.OpenConnections(_openConnections.Count);
        _alignedScope?.OpenConnections(_openConnections.Count);
    }

    void UpdatePooledConnections(int delta)
    {
        lock (_gate)
        {
            _pooledConnections += delta;
            _scope.ConnectionsAddedToPool(_pooledConnections);
            _alignedScope?.ConnectionsAddedToPool(_pooledConnections);
        }
    }

    void UpdateCheckedOutConnections(int delta)
    {
        lock (_gate)
        {
            _checkedOutConnections += delta;
            _scope.CheckedOutConnections(_checkedOutConnections);
            _alignedScope?.CheckedOutConnections(_checkedOutConnections);
        }
    }

    void UpdateCommands(int delta)
    {
        lock (_gate)
        {
            _commands += delta;
            _scope.Commands(_commands);
            _alignedScope?.Commands(_commands);
        }
    }
}
