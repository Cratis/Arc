// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Owns the native clients a <see cref="MongoDBClientFactory"/> shares, and closes them with the service provider.
/// </summary>
/// <remarks>
/// The factory is registered under several service types, and a service provider would dispose it once for each of them,
/// in the order they were first resolved. A holder with a single registration, resolved before the factory, is instead
/// disposed after every service that received the factory or one of its clients.
/// </remarks>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
[Singleton]
internal sealed class SharedMongoDBClients(ILogger<MongoDBClientFactory> logger) : IDisposable
{
    readonly Lock _lock = new();
    readonly List<IMongoClient> _clients = [];
    bool _disposed;

    /// <summary>
    /// Gets how long disposal waits for the clients to close.
    /// </summary>
    /// <remarks>
    /// The driver ends its server sessions while closing, which blocks when the server has stopped answering.
    /// </remarks>
    internal TimeSpan CloseTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public void Dispose()
    {
        IMongoClient[] clients;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            Volatile.Write(ref _disposed, true);
            clients = [.. _clients];
            _clients.Clear();
        }

        var closing = clients.Select(client => Task.Run(() => Close(client))).ToArray();
        if (!Task.WaitAll(closing, CloseTimeout))
        {
            logger.ClosingSharedClientsTimedOut(closing.Count(_ => !_.IsCompleted), CloseTimeout);
        }
    }

    /// <summary>
    /// Creates a client that closes with this instance.
    /// </summary>
    /// <param name="createClient">Creates the native client.</param>
    /// <returns>The native client.</returns>
    /// <exception cref="ObjectDisposedException">The clients are closed.</exception>
    internal IMongoClient Create(Func<IMongoClient> createClient)
    {
        // Creating inside the lock prevents a client from being created after disposal, when nothing would close it.
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, typeof(MongoDBClientFactory));
            var client = createClient();
            _clients.Add(client);
            return client;
        }
    }

    /// <summary>
    /// Throws when the clients are closed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The clients are closed.</exception>
    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), typeof(MongoDBClientFactory));

    void Close(IMongoClient client)
    {
        try
        {
            MongoDBClientFactory.DisposeNativeClient(client);
        }
        catch (Exception ex)
        {
            logger.ClosingSharedClientFailed(ex);
        }
    }
}
