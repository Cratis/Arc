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
            Report(() => logger.ClosingSharedClientsTimedOut(closing.Count(_ => !_.IsCompleted), CloseTimeout));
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
        ThrowIfDisposed();

        // Created outside the lock: the application's cluster event subscribers run here and must not hold up disposal.
        var client = createClient();
        lock (_lock)
        {
            if (!_disposed)
            {
                _clients.Add(client);
                return client;
            }
        }

        // Disposed while the client was created, so nothing else would close it.
        Close(client);
        throw new ObjectDisposedException(typeof(MongoDBClientFactory).FullName);
    }

    /// <summary>
    /// Throws when the clients are closed.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The clients are closed.</exception>
    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), typeof(MongoDBClientFactory));

    static void Report(Action log)
    {
        try
        {
            log();
        }
        catch
        {
            // A logging provider can already be shut down. That must not stop the service provider from being disposed.
        }
    }

    void Close(IMongoClient client)
    {
        try
        {
            MongoDBClientFactory.DisposeNativeClient(client);
        }
        catch (Exception ex)
        {
            Report(() => logger.ClosingSharedClientFailed(ex));
        }
    }
}
