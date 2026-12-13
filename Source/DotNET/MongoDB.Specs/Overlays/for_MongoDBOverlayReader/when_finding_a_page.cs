// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.Overlays.for_MongoDBOverlayReader;

public class when_finding_a_page : given.a_reader_in_a_rehearsal
{
    async Task Because() => await _reader.Find(
        null,
        Builders<BsonDocument>.Filter.Gt("balance", 100),
        new FindOptions<BsonDocument, BsonDocument>
        {
            Sort = Builders<BsonDocument>.Sort.Ascending("name"),
            Skip = 10,
            Limit = 5
        },
        CancellationToken.None);

    [Fact] void should_read_the_rehearsal_on_top_of_production_first() => IndexOfStage("$group").ShouldBeLessThan(_stages.Count - 4);
    [Fact] void should_filter_on_what_the_rehearsal_has() => _stages[^4].ShouldEqual(BsonDocument.Parse("{ $match: { balance: { $gt: 100 } } }"));
    [Fact] void should_sort_the_overlaid_documents() => _stages[^3].ShouldEqual(BsonDocument.Parse("{ $sort: { name: 1 } }"));
    [Fact] void should_skip_to_the_page_after_overlaying() => _stages[^2].ShouldEqual(BsonDocument.Parse("{ $skip: 10 }"));
    [Fact] void should_limit_to_the_page_size_last() => _stages[^1].ShouldEqual(BsonDocument.Parse("{ $limit: 5 }"));
}
