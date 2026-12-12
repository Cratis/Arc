// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayReader;

public class when_counting : given.a_reader_in_a_rehearsal
{
    long _count;

    void Establish() => _results = [new BsonDocument("count", 3)];

    async Task Because() => _count = await _reader.Count(null, Builders<BsonDocument>.Filter.Gt("balance", 100), null, CancellationToken.None);

    [Fact] void should_drop_what_the_rehearsal_removed() => _stages[0].ShouldEqual(BsonDocument.Parse("{ $match: { _id: { $nin: ['removed-account'] } } }"));
    [Fact] void should_count_the_overlaid_documents_matching_the_filter() => _stages[^2].ShouldEqual(BsonDocument.Parse("{ $match: { balance: { $gt: 100 } } }"));
    [Fact] void should_count_last() => _stages[^1].ShouldEqual(BsonDocument.Parse("{ $count: 'count' }"));
    [Fact] void should_return_the_count() => _count.ShouldEqual(3L);
}
