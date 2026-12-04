// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.given;

namespace Cratis.Arc.MongoDB.for_MongoDBDatabaseWatch.when_counting_changes;

public class and_an_observation_watches_the_collection : a_database_watch
{
    IDisposable _interest;

    void Establish() => _interest = _watch.TrackInterest([new("testdb", "items")]);

    void Destroy() => _interest.Dispose();

    async Task Because()
    {
        _worker = _watch.Run("testdb");
        await _delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact] void should_count_the_change_as_observed() => _changesCounted.ShouldContainOnly([("Insert", true)]);
}
