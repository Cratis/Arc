// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Arc.MongoDB.for_MongoDBWatcher.when_getting_changes_for_a_database;

public class and_two_clients_have_separate_clusters : given.watched_databases
{
    IMongoDatabase _secondDatabase;
    IObservable<ChangeStreamDocument<BsonDocument>> _first;
    IObservable<ChangeStreamDocument<BsonDocument>> _second;

    void Establish()
    {
        _first = _watcher.GetChanges(DatabaseOnItsOwnCluster());
        _secondDatabase = DatabaseOnItsOwnCluster();
    }

    void Because() => _second = _watcher.GetChanges(_secondDatabase);

    [Fact] void should_not_depend_on_the_stream_of_the_other_client() => Assert.NotSame(_first, _second);
    [Fact] void should_share_the_stream_within_the_same_cluster() => Assert.Same(_second, _watcher.GetChanges(_secondDatabase));

    static IMongoDatabase DatabaseOnItsOwnCluster()
    {
        var (client, database, _) = DatabaseOn("shared-server:27017");
        var cluster = Substitute.For<ICluster>();
        cluster.ClusterId.Returns(new ClusterId());
        client.Cluster.Returns(cluster);
        return database;
    }
}
