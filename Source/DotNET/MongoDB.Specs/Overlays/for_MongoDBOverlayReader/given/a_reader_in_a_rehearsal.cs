// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayReader.given;

public class a_reader_in_a_rehearsal : Specification
{
    protected IMongoCollection<BsonDocument> _collection;
    protected IMongoDBReadModelTombstones _tombstones;
    protected MongoDBOverlayReader<BsonDocument> _reader;
    protected List<BsonDocument> _stages = [];
    protected IReadOnlyList<BsonDocument> _results = [];

    void Establish()
    {
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace("bank", "accounts"));
        _collection.DocumentSerializer.Returns(BsonDocumentSerializer.Instance);
        _collection.Settings.Returns(new MongoCollectionSettings());
        _collection.Database.Returns(Substitute.For<IMongoDatabase>());

        _tombstones = Substitute.For<IMongoDBReadModelTombstones>();
        _tombstones.GetRemoved(Arg.Any<IMongoDatabase>(), ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "accounts", Arg.Any<CancellationToken>())
            .Returns(["removed-account"]);

        _collection.AggregateAsync(Arg.Any<PipelineDefinition<BsonDocument, BsonDocument>>(), Arg.Any<AggregateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Capture(call.Arg<PipelineDefinition<BsonDocument, BsonDocument>>());
                return Task.FromResult(CursorOver(_results));
            });

        _reader = new(_collection, ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")), _tombstones);
    }

    protected int IndexOfStage(string name) => _stages.FindIndex(_ => _.GetElement(0).Name == name);

    static IAsyncCursor<T> CursorOver<T>(IReadOnlyList<T> items)
    {
        var cursor = Substitute.For<IAsyncCursor<T>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns(items);
        return cursor;
    }

    void Capture<TResult>(PipelineDefinition<BsonDocument, TResult> pipeline) =>
        _stages = [.. pipeline.Render(new(_collection.DocumentSerializer, _collection.Settings.SerializerRegistry)).Documents];
}
