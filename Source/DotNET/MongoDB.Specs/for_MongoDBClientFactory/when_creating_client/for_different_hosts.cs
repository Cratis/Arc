// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory.when_creating_client;

public class for_different_hosts : Specification
{
    MongoDBClientFactory _factory;
    IMongoClient _first;
    IMongoClient _second;

    void Establish() => _factory = new(
        Substitute.For<IMongoServerResolver>(),
        Substitute.For<IMeter<IMongoClient>>(),
        Options.Create(new MongoDBOptions { EnableResilience = false }),
        NullLogger<MongoDBClientFactory>.Instance,
        _ => Substitute.For<IMongoClient>());

    void Because()
    {
        _first = _factory.Create("mongodb://first.example:27017");
        _second = _factory.Create("mongodb://second.example:27017");
    }

    [Fact] void should_return_distinct_clients() => _first.ShouldNotBeSame(_second);
}
