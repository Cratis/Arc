// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;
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
/// <para>
/// Chronicle keeps the tombstones of a rehearsal or branch with its event store data, one document per instance with the
/// <c>suffix</c> of its read models, the <c>container</c> (the collection name) and the canonical <c>key</c>:
/// </para>
/// <list type="bullet">
/// <item><description>a rehearsal: <c>branch-tombstones</c> in its own database, <c>{event store}+es+{namespace}~{rehearsal}</c>;</description></item>
/// <item><description>a branch of production: <c>branch-tombstones~{branch}</c> in <c>{event store}+es+{namespace}</c>;</description></item>
/// <item><description>a branch of a rehearsal: <c>branch-tombstones~{branch}</c> in the rehearsal's database.</description></item>
/// </list>
/// <para>
/// The read models of the default tenant live in <c>{event store}</c> and belong to the namespace <c>Default</c>; those of
/// another tenant live in <c>{event store}+{tenant}</c>.
/// </para>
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
    public CollectionNamespace? GetLocation(IMongoDatabase readModels, ReadModelOverlayLayer layer)
    {
        var tenant = tenants.Current;
        var @namespace = layer.GetEventStoreNamespace(tenant.IsDefault ? DefaultNamespace : tenant.Value);
        return new(new DatabaseNamespace($"{options.CurrentValue.Database}+es+{@namespace}"), layer.GetEventStoreName(CollectionName));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<string>> GetRemoved(IMongoDatabase readModels, ReadModelOverlayLayer layer, string collection, CancellationToken cancellationToken = default)
    {
        if (GetLocation(readModels, layer) is not { } location)
        {
            return [];
        }

        var tombstones = readModels.Client
            .GetDatabase(location.DatabaseNamespace.DatabaseName)
            .GetCollection<BsonDocument>(location.CollectionName);
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("suffix", layer.Suffix),
            Builders<BsonDocument>.Filter.Eq("container", collection));
        var documents = await tombstones
            .Find(filter)
            .Project(Builders<BsonDocument>.Projection.Include("key").Exclude("_id"))
            .ToListAsync(cancellationToken);
        return [.. documents.Where(_ => _.TryGetValue("key", out var key) && key.IsString).Select(_ => _["key"].AsString)];
    }
}
