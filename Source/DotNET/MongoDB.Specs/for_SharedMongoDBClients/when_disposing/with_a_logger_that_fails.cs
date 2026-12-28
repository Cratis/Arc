// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_SharedMongoDBClients.when_disposing;

public class with_a_logger_that_fails : Specification
{
    SharedMongoDBClients _clients;
    Exception _exception;

    void Establish()
    {
        var logger = Substitute.For<ILogger<MongoDBClientFactory>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(_ => throw new ObjectDisposedException("logging"));
        var client = Substitute.For<IMongoClient>();
        client.When(_ => _.Dispose()).Do(_ => throw new InvalidOperationException("Cannot close"));
        _clients = new(logger);
        _clients.Create(() => client);
    }

    void Because() => _exception = Catch.Exception(_clients.Dispose);

    [Fact] void should_not_fail() => _exception.ShouldBeNull();
}
