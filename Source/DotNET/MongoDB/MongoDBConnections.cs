// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.Connections;
using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBConnections"/>.
/// </summary>
/// <remarks>
/// Resolves through <see cref="MongoDBOptions.ConnectionResolution"/> when it is configured, else through the
/// application-wide <see cref="ArcOptions.ConnectionResolution"/>. Without either, the connection is the one <see cref="IMongoServerResolver"/> and
/// <see cref="IMongoDatabaseNameResolver"/> describe — exactly as without this type.
/// Holds no tenant state of its own: every resolution reads the current tenant, and everything kept is keyed by it.
/// </remarks>
/// <param name="options">The <see cref="IOptions{TOptions}"/> for <see cref="MongoDBOptions"/>.</param>
/// <param name="connectionResolvers">The <see cref="IConnectionResolvers"/> shared with the other storage integrations.</param>
/// <param name="serverResolver">The <see cref="IMongoServerResolver"/> giving the configured server.</param>
/// <param name="databaseNameResolver">The <see cref="IMongoDatabaseNameResolver"/> giving the database name when none is resolved.</param>
/// <param name="tenantIdAccessor">The <see cref="ITenantIdAccessor"/>.</param>
/// <param name="clientFactory">The <see cref="IMongoDBClientFactory"/> creating the clients.</param>
[Singleton]
public class MongoDBConnections(
    IOptions<MongoDBOptions> options,
    IConnectionResolvers connectionResolvers,
    IMongoServerResolver serverResolver,
    IMongoDatabaseNameResolver databaseNameResolver,
    ITenantIdAccessor tenantIdAccessor,
    IMongoDBClientFactory clientFactory) : IMongoDBConnections
{
    readonly ConcurrentDictionary<string, MongoDBConnectionResolutionHooks> _hooks = new();
    readonly ExistingDatabaseSpelling _spelling = new(TimeProvider.System);

    /// <inheritdoc/>
    public MongoDBConnection Resolve()
    {
        var resolver = connectionResolvers.For(options.Value.ConnectionResolution);
        if (resolver is null)
        {
            var client = clientFactory.Create();
            return new(client, _spelling.For(client, databaseNameResolver.Resolve()));
        }

        var request = ConnectionRequest.ForTenant(WellKnownConnectionStorage.MongoDB, ConnectionPurpose.Runtime, tenantIdAccessor.Current);

        // Resolved while creating scoped services, which cannot be awaited. A resolution is cached, so this only waits
        // when the cache is empty or expired.
        var resolved = resolver.Resolve(request).GetAwaiter().GetResult();
        var hooks = _hooks.GetOrAdd(request.ToKey(), static (_, state) => new(state.Resolver, state.Request, TimeProvider.System), (Resolver: resolver, Request: request));

        var settings = resolved.ToMongoClientSettings(serverResolver.Resolve(), hooks);
        settings.ClusterConfigurator = hooks.ConfigureCluster;

        var resolvedClient = clientFactory.Create(settings);
        return new(resolvedClient, resolved.Database ?? _spelling.For(resolvedClient, databaseNameResolver.Resolve()));
    }
}
