// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.given;
using MongoDB.Bson;

namespace Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.when_counting_changes;

public class and_no_observation_watches_the_collection : a_database_watch
{
    BsonDocument _deliveredToken;

    async Task Because()
    {
        _worker = _watch.Run("testdb");
        _deliveredToken = (await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5))).ResumeToken;
    }

    [Fact] void should_count_the_insert_as_unobserved() => _changesCounted.ShouldContainOnly([("Insert", false)]);
    [Fact] void should_still_deliver_the_change() => _deliveredToken.ShouldEqual(_resumeToken);
}
