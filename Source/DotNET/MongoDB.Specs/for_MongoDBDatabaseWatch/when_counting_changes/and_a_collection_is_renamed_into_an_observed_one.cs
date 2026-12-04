// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.given;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.when_counting_changes;

public class and_a_collection_is_renamed_into_an_observed_one : a_database_watch
{
    IDisposable _interest;

    void Establish()
    {
        _firstCursor.Current.Returns([new ChangeStreamDocument<BsonDocument>(
            new BsonDocument
            {
                { "_id", _resumeToken },
                { "operationType", "rename" },
                { "ns", new BsonDocument { { "db", "testdb" }, { "coll", "staging" } } },
                { "to", new BsonDocument { { "db", "testdb" }, { "coll", "items" } } }
            },
            BsonDocumentSerializer.Instance)]);
        _interest = _watch.TrackInterest([new("testdb", "items")]);
    }

    void Destroy() => _interest.Dispose();

    async Task Because()
    {
        _worker = _watch.Run("testdb");
        await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_count_the_rename_as_observed() => _changesCounted.ShouldContainOnly([("Rename", true)]);
}
