// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.Overlays;
using Cratis.Arc.MongoDB.Sinks;
using Cratis.Arc.Rehearsals.ReadModels;
using Cratis.Serialization;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoCollectionAdapter.given;

public class an_adapter : Specification
{
    protected IMongoCollection<Item> _collection;
    protected IReadModelOverlays _overlays;
    protected MongoCollectionAdapter<Item> _adapter;

    void Establish()
    {
        var namingPolicy = Substitute.For<INamingPolicy>();
        namingPolicy.GetReadModelName(Arg.Any<Type>()).Returns(ci => ci.Arg<Type>().Name.ToLowerInvariant());
        namingPolicy.GetPropertyName(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        DatabaseExtensions.SetNamingPolicy(namingPolicy);

        var serializer = BsonSerializer.LookupSerializer<Item>();
        _collection = Substitute.For<IMongoCollection<Item>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace("shop", "item"));
        _collection.DocumentSerializer.Returns(serializer);
        _collection.Settings.Returns(new MongoCollectionSettings());
        _collection.AggregateAsync(Arg.Any<PipelineDefinition<Item, Item>>(), Arg.Any<AggregateOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Substitute.For<IAsyncCursor<Item>>()));

        var database = Substitute.For<IMongoDatabase>();
        database.GetCollection<Item>("item", Arg.Any<MongoCollectionSettings>()).Returns(_collection);
        _collection.Database.Returns(database);
        var databases = Substitute.For<IMongoDBReadModelDatabases>();
        databases.GetFor(typeof(Item)).Returns(database);

        _overlays = Substitute.For<IReadModelOverlays>();
        var tombstones = Substitute.For<IMongoDBReadModelTombstones>();
        tombstones.GetRemoved(Arg.Any<IMongoDatabase>(), Arg.Any<ReadModelOverlayLayer>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        _adapter = new(database, databases, _overlays, tombstones);
    }

    public class Item
    {
        public string Id { get; set; } = string.Empty;
    }
}
