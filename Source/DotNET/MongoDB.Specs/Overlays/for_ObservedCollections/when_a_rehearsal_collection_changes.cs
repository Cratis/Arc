// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_ObservedCollections;

public class when_a_rehearsal_collection_changes : Specification
{
    ObservedCollections _observed;
    bool _rehearsalChangeIsRelevant;
    bool _otherChangeIsRelevant;

    void Establish()
    {
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.CollectionNamespace.Returns(new CollectionNamespace("bank", "accounts"));
        var tombstones = Substitute.For<IMongoDBReadModelTombstones>();
        tombstones.GetLocation(Arg.Any<IMongoDatabase>(), Arg.Any<ReadModelOverlayLayer>()).Returns(new CollectionNamespace("bank+es+Default~staging", "branch-tombstones"));
        _observed = ObservedCollections.For(collection, ReadModelOverlay.ForRehearsal(new RehearsalName("Staging")), tombstones);
    }

    void Because()
    {
        _rehearsalChangeIsRelevant = _observed.IsRelevant(Change("accounts~staging"));
        _otherChangeIsRelevant = _observed.IsRelevant(Change("accounts~demo"));
    }

    [Fact] void should_watch_the_rehearsal_and_production() => _observed.InDatabase.Select(_ => _.CollectionName).ShouldContainOnly(["accounts~staging", "accounts"]);
    [Fact] void should_watch_the_tombstones() => _observed.Tombstones.Select(_ => _.FullName).ShouldContainOnly(["bank+es+Default~staging.branch-tombstones"]);
    [Fact] void should_apply_a_change_of_the_rehearsal() => _rehearsalChangeIsRelevant.ShouldBeTrue();
    [Fact] void should_ignore_a_change_of_another_rehearsal() => _otherChangeIsRelevant.ShouldBeFalse();

    static ChangeStreamDocument<BsonDocument> Change(string collection) => new(
        new BsonDocument
        {
            { "_id", new BsonDocument("_data", "1") },
            { "operationType", "insert" },
            { "ns", new BsonDocument { { "db", "bank" }, { "coll", collection } } },
            { "documentKey", new BsonDocument("_id", "a1") }
        },
        global::MongoDB.Bson.Serialization.Serializers.BsonDocumentSerializer.Instance);
}
