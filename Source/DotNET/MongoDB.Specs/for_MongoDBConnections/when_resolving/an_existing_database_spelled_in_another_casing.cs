// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBConnections.when_resolving;

public class an_existing_database_spelled_in_another_casing : given.mongodb_connections
{
    MongoDBConnection _result;

    void Establish()
    {
        _databaseNameResolver.Resolve().Returns("app+hive-consulting");
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns(["admin", "app+Hive-Consulting"]);
        _client.ListDatabaseNames(Arg.Any<CancellationToken>()).Returns(cursor);
    }

    void Because() => _result = _connections.Resolve();

    [Fact] void should_open_the_database_under_the_spelling_it_has() => _result.DatabaseName.ShouldEqual("app+Hive-Consulting");
}
