// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBConnections.when_resolving;

public class a_database_that_does_not_exist_yet : given.mongodb_connections
{
    MongoDBConnection _result;

    void Establish()
    {
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns(["admin", "app+other"]);
        _client.ListDatabaseNames(Arg.Any<CancellationToken>()).Returns(cursor);
    }

    void Because() => _result = _connections.Resolve();

    [Fact] void should_use_the_name_as_resolved() => _result.DatabaseName.ShouldEqual("app+acme");
}
