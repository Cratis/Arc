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
using Polly;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Creates shared and caller-owned MongoDB clients.
/// </summary>
/// <remarks>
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
    ILogger<MongoDBClientFactory> logger) : IMongoDBClientFactory, IMongoDBOwnedClientFactory
{
    static readonly Lazy<ProxyGenerator> _proxyGenerator = new(static () => new());

#pragma warning disable CA2000 // Dispose objects before losing scope - we're returning the client
    readonly Func<MongoClientSettings, IMongoClient> _createClient = settings => new MongoClient(settings);
#pragma warning restore CA2000 // Dispose objects before losing scope
    readonly ConcurrentDictionary<ClientKey, IMongoClient> _clients = new();
    readonly ConcurrentDictionary<string, Lazy<MongoDBClientInstrumentation>> _instrumentation = new();
    readonly IMeter<MongoDBClientFactory>? _alignedMeter;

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
    /// authentication, TLS, replica set, direct or load-balanced connection, server API, read preference, read and write
    /// concerns and the <see cref="MongoClientSettings.ClusterConfigurator"/> instance. Settings that differ in any of
    /// these get their own client instead of silently receiving the first caller's.
    /// </remarks>
    public IMongoClient Create(MongoClientSettings settings) =>
        _clients.GetOrAdd(
            ClientKey.From(settings),
            static (key, state) => state.Factory.CreateImplementation(state.Settings, key.Servers),
            (Factory: this, Settings: settings));

    /// <inheritdoc/>
    public IMongoClient Create(MongoUrl url) => Create(MongoClientSettings.FromUrl(url));

    /// <inheritdoc/>
    public IMongoClient Create(string connectionString) => Create(MongoClientSettings.FromConnectionString(connectionString));

    /// <inheritdoc/>
    public IMongoClient CreateOwned(MongoClientSettings settings)
    {
        var client = CreateNativeClient(settings, MongoServerKey.Format(settings.Servers));
        var handle = new MongoClientHandle(client, () => DisposeOwnedClient(client));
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

    static void DisposeOwnedClient(IMongoClient client)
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

    IMongoClient CreateImplementation(MongoClientSettings settings, string serverKey)
    {
        var client = CreateNativeClient(settings, serverKey);
        return options.Value.EnableResilience ? WrapWithResilience(client, leaveOpen: true) : new SharedMongoClient(client);
    }

    IMongoClient CreateNativeClient(MongoClientSettings settings, string serverKey)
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
            configureCluster?.Invoke(builder);
            ClusterConfigurator(serverKey, builder);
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

    readonly record struct ClientKey(string Servers, MongoClientSettings Settings)
    {
        public static ClientKey From(MongoClientSettings settings)
        {
            // A frozen copy: callers may keep changing their own settings, which must not change the key.
            var snapshot = settings.Clone();
            snapshot.Servers = snapshot.Servers.OrderBy(static server => server.ToString(), StringComparer.Ordinal).ToArray();
            return new(MongoServerKey.Format(settings.Servers), snapshot.Freeze());
        }
    }

    MongoDBClientInstrumentation CreateInstrumentation(string serverKey) => new(
        meter.BeginScope(serverKey),
        _alignedMeter?.BeginScope(new Dictionary<string, object> { ["Server"] = serverKey }));
}
