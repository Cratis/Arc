// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Tenancy;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBReadModelTombstones"/> that reads the tombstones Chronicle keeps.
/// </summary>
/// <param name="options">The <see cref="MongoDBOptions"/>, whose database is the name of the event store.</param>
/// <param name="tenants">The <see cref="ITenantIdAccessor"/> giving the tenant, and with it the namespace.</param>
/// <remarks>
/// Chronicle keeps the tombstones of a namespace in the <c>branch-tombstones</c> collection of the namespace's event
/// store database, <c>{event store}+es+{namespace}</c>, one document per instance with the <c>suffix</c> of the rehearsal
/// or branch, the <c>container</c> (the collection name) and the canonical <c>key</c>. The read models of the default
/// tenant live in <c>{event store}</c> and belong to the namespace <c>Default</c>; those of another tenant live in
/// <c>{event store}+{tenant}</c>.
/// </remarks>
[IgnoreConvention]
public class ChronicleMongoDBReadModelTombstones(IOptionsMonitor<MongoDBOptions> options, ITenantIdAccessor tenants) : IMongoDBReadModelTombstones
{
    /// <summary>
    /// The name of the collection Chronicle keeps the tombstones in.
    /// </summary>
    public const string CollectionName = "branch-tombstones";

    /// <summary>
    /// The name of Chronicle's default namespace.
    /// </summary>
    public const string DefaultNamespace = "Default";

    /// <inheritdoc/>
    public CollectionNamespace? GetLocation(IMongoDatabase readModels)
    {
        var tenant = tenants.Current;
        var @namespace = tenant.IsDefault ? DefaultNamespace : tenant.Value;
        return new(new DatabaseNamespace($"{options.CurrentValue.Database}+es+{@namespace}"), CollectionName);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> GetRemoved(IMongoDatabase readModels, string suffix, string collection, CancellationToken cancellationToken = default)
    {
        if (GetLocation(readModels) is not { } location)
        {
            return [];
        }

        var tombstones = readModels.Client
            .GetDatabase(location.DatabaseNamespace.DatabaseName)
            .GetCollection<BsonDocument>(location.CollectionName);
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("suffix", suffix),
            Builders<BsonDocument>.Filter.Eq("container", collection));
        var documents = await tombstones
            .Find(filter)
            .Project(Builders<BsonDocument>.Projection.Include("key").Exclude("_id"))
            .ToListAsync(cancellationToken);
        return [.. documents.Where(_ => _.TryGetValue("key", out var key) && key.IsString).Select(_ => _["key"].AsString)];
    }
}
