// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Castle.DynamicProxy;
using Cratis.Arc.MongoDB.Resilience;
using Cratis.DependencyInjection;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;
using MongoDB.Driver.Core.Events;
using Polly;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Creates shared and caller-owned MongoDB clients.
/// </summary>
/// <remarks>
/// Disposing the factory closes the shared clients it created. Caller-owned clients stay open until their owner disposes them.
/// Initializes a new instance of the <see cref="MongoDBClientFactory"/> class.
/// </remarks>
/// <param name="serverResolver"><see cref="IMongoServerResolver"/> for resolving the server.</param>
/// <param name="meter"><see cref="IMeter{T}"/> for metering.</param>
/// <param name="options"><see cref="IOptions{TOptions}"/> for getting the options.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
[Singleton]
public class MongoDBClientFactory(
    IMongoServerResolver serverResolver,
    [FromKeyedServices(Internals.MeterName)] IMeter<IMongoClient> meter,
    IOptions<MongoDBOptions> options,
    ILogger<MongoDBClientFactory> logger) : IMongoDBClientFactory, IMongoDBOwnedClientFactory, IDisposable
{
    static readonly Lazy<ProxyGenerator> _proxyGenerator = new(static () => new());

#pragma warning disable CA2000 // Dispose objects before losing scope - we're returning the client
    readonly Func<MongoClientSettings, IMongoClient> _createClient = settings => new MongoClient(settings);
#pragma warning restore CA2000 // Dispose objects before losing scope
    readonly ConcurrentDictionary<MongoClientIdentity, IMongoClient> _clients = new();
    readonly List<IMongoClient> _nativeSharedClients = [];
    readonly Lock _lifetime = new();
    readonly AuthenticationFailureListeners _failureListeners = new();
    readonly ConcurrentDictionary<string, Lazy<MongoDBClientInstrumentation>> _instrumentation = new();
    readonly IMeter<MongoDBClientFactory>? _alignedMeter;
    volatile bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDBClientFactory"/> class with additive MongoDB metering.
    /// </summary>
    /// <param name="serverResolver">The server resolver.</param>
    /// <param name="meter">The legacy client meter.</param>
    /// <param name="options">The MongoDB options.</param>
    /// <param name="logger">The factory logger.</param>
    /// <param name="alignedMeter">The meter for dotted instruments.</param>
    public MongoDBClientFactory(
        IMongoServerResolver serverResolver,
        [FromKeyedServices(Internals.MeterName)] IMeter<IMongoClient> meter,
        IOptions<MongoDBOptions> options,
        ILogger<MongoDBClientFactory> logger,
        IMeter<MongoDBClientFactory> alignedMeter) : this(serverResolver, meter, options, logger) => _alignedMeter = alignedMeter;

    /// <summary>
    /// Initializes a new instance of the <see cref="MongoDBClientFactory"/> class with a native client constructor.
    /// </summary>
    /// <param name="serverResolver">The server resolver.</param>
    /// <param name="meter">The client meter.</param>
    /// <param name="options">The MongoDB options.</param>
    /// <param name="logger">The factory logger.</param>
    /// <param name="createClient">The native client constructor.</param>
    internal MongoDBClientFactory(
        IMongoServerResolver serverResolver,
        IMeter<IMongoClient> meter,
        IOptions<MongoDBOptions> options,
        ILogger<MongoDBClientFactory> logger,
        Func<MongoClientSettings, IMongoClient> createClient) : this(serverResolver, meter, options, logger) => _createClient = createClient;

    /// <inheritdoc/>
    public IMongoClient Create() => Create(serverResolver.Resolve());

    /// <inheritdoc/>
    /// <remarks>
    /// Clients are shared only when everything that decides how they connect is equal: the servers (in any order), the
    /// authentication, TLS, replica set, direct or load-balanced connection, server API, read preference and read and
    /// write concerns (see <see cref="MongoClientIdentity"/>). Settings that differ in any of these get their own client
    /// instead of silently receiving the first caller's. The cluster configurator delegate is not compared: resolved
    /// scopes create a new one each time, which would otherwise create a connection pool per scope. Instead, every
    /// <see cref="MongoDBConnectionResolutionHooks"/> that asks for a shared client is told when a connection of that
    /// client fails to authenticate.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">The factory is disposed.</exception>
    public IMongoClient Create(MongoClientSettings settings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var identity = MongoClientIdentity.From(settings);

        // Every scope sharing the client must hear about a failed authentication, not just the one that created it.
        if (settings.ClusterConfigurator?.Target is MongoDBConnectionResolutionHooks hooks)
        {
            _failureListeners.Register(identity, hooks);
        }

        if (_clients.TryGetValue(identity, out var existing))
        {
            return existing;
        }

        // Creating under the lock means a client is never created twice and discarded, nor created after disposal: the
        // driver would keep the cluster of either for the lifetime of the process.
        lock (_lifetime)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _clients.GetOrAdd(
                identity,
                static (identity, state) => state.Factory.CreateImplementation(state.Settings, identity),
                (Factory: this, Settings: settings));
        }
    }

    /// <inheritdoc/>
    public IMongoClient Create(MongoUrl url) => Create(MongoClientSettings.FromUrl(url));

    /// <inheritdoc/>
    public IMongoClient Create(string connectionString) => Create(MongoClientSettings.FromConnectionString(connectionString));

    /// <inheritdoc/>
    public IMongoClient CreateOwned(MongoClientSettings settings)
    {
        var client = CreateNativeClient(settings, MongoServerKey.Format(settings.Servers), null);
        var handle = new MongoClientHandle(client, () => DisposeNativeClient(client));
        try
        {
            return options.Value.EnableResilience ? WrapWithResilience(handle, leaveOpen: false) : handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        IMongoClient[] clients;
        lock (_lifetime)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            clients = [.. _nativeSharedClients];
            _nativeSharedClients.Clear();
            _clients.Clear();
        }

        foreach (var client in clients)
        {
            try
            {
                DisposeNativeClient(client);
            }
            catch (Exception ex)
            {
                logger.DisposingSharedClientFailed(ex);
            }
        }
    }

    /// <summary>
    /// Tell every scope sharing a client that one of its connections failed to open.
    /// </summary>
    /// <param name="identity">The <see cref="MongoClientIdentity"/> of the shared client.</param>
    /// <param name="event">The <see cref="ConnectionOpeningFailedEvent"/>.</param>
    internal void NotifyFailure(MongoClientIdentity identity, ConnectionOpeningFailedEvent @event)
    {
        foreach (var listener in _failureListeners.For(identity))
        {
            try
            {
                listener.OnConnectionOpeningFailed(@event);
            }
            catch (Exception ex)
            {
                logger.AuthenticationFailureListenerFailed(ex);
            }
        }
    }

    static IMongoClient WrapWithResilience(IMongoClient client, bool leaveOpen)
    {
        // No retry strategy: the collection interceptors complete the caller's task inside the callback for every
        // outcome, so nothing reaches a strategy and a retry could never trigger.
        var proxyGenerator = _proxyGenerator.Value;
        var clientInterceptor = new MongoClientInterceptor(proxyGenerator, ResiliencePipeline.Empty, client);
        IInterceptor[] interceptors = leaveOpen ? [clientInterceptor, new MongoClientDisposeInterceptor()] : [clientInterceptor];

        // Castle caches generation options on the proxy type; keep client references in per-proxy interceptors only.
        return proxyGenerator.CreateInterfaceProxyWithTargetInterface(
            client,
            new ProxyGenerationOptions { Selector = new MongoClientInterceptorSelector() },
            interceptors);
    }

    static void DisposeNativeClient(IMongoClient client)
    {
        var cluster = (client as MongoClient)?.Cluster;
        try
        {
            client.Dispose();
        }
        finally
        {
            // The driver retains clusters after disposing clients. The per-client configurator makes this
            // cluster unique, so removing it also releases the pool and event subscriptions.
            if (cluster is not null)
            {
                ClusterRegistry.Instance.UnregisterAndDisposeCluster(cluster);
            }
        }
    }

    IMongoClient CreateImplementation(MongoClientSettings settings, MongoClientIdentity identity)
    {
        var client = CreateNativeClient(settings, identity.Servers, identity);
        _nativeSharedClients.Add(client);
        return options.Value.EnableResilience ? WrapWithResilience(client, leaveOpen: true) : new SharedMongoClient(client);
    }

    IMongoClient CreateNativeClient(MongoClientSettings settings, string serverKey, MongoClientIdentity? sharedIdentity)
    {
        // Keep factory callbacks off the caller's settings so reusing them does not accumulate subscriptions.
        var configuredSettings = settings.Clone();
        if (options.Value.DirectConnection is true)
        {
            configuredSettings.DirectConnection = true;
        }
        var configureCluster = configuredSettings.ClusterConfigurator;
        configuredSettings.ClusterConfigurator = builder =>
        {
            // The hooks of resolved scopes are notified through the shared dispatch below, once each.
            if (configureCluster is not null && !(sharedIdentity is not null && configureCluster.Target is MongoDBConnectionResolutionHooks))
            {
                configureCluster(builder);
            }

            ClusterConfigurator(serverKey, builder);
            if (sharedIdentity is not null)
            {
                builder.Subscribe<ConnectionOpeningFailedEvent>(@event => NotifyFailure(sharedIdentity, @event));
            }
        };

        logger.CreateClient(serverKey);
        return _createClient(configuredSettings);
    }

    void ClusterConfigurator(string serverKey, ClusterBuilder builder)
    {
        // Instruments are tagged by server, not credential or client. Reuse the scopes and counters so a
        // new cluster does not reset another cluster's gauges or leave per-client state in the factory.
        var instrumentation = _instrumentation.GetOrAdd(serverKey, static (key, factory) => new(() => factory.CreateInstrumentation(key)), this);
        instrumentation.Value.Subscribe(builder);
        new MongoDBCommandLogging(logger, options.Value.LogCommandBodies).Subscribe(builder);
    }

    MongoDBClientInstrumentation CreateInstrumentation(string serverKey) => new(
        meter.BeginScope(serverKey),
        _alignedMeter?.BeginScope(new Dictionary<string, object> { ["Server"] = serverKey }));
}
