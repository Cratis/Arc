// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory;

public class when_creating_owned_clients : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_dispose_each_uncached_client_only_once_without_disposing_other_clients(bool enableResilience)
    {
        var cachedNative = Substitute.For<IMongoClient>();
        var firstNative = Substitute.For<IMongoClient>();
        var secondNative = Substitute.For<IMongoClient>();
        var clients = new Queue<IMongoClient>([cachedNative, firstNative, secondNative]);
        var factory = new MongoDBClientFactory(
            Substitute.For<IMongoServerResolver>(),
            Substitute.For<IMeter<IMongoClient>>(),
            Options.Create(new MongoDBOptions { EnableResilience = enableResilience }),
            NullLogger<MongoDBClientFactory>.Instance,
            _ => clients.Dequeue());
        var settings = MongoClientSettings.FromConnectionString("mongodb://localhost:27017");
        using var cached = factory.Create(settings);

        using var first = factory.CreateOwned(settings);
        using var second = factory.CreateOwned(settings);
        first.Dispose();
        first.Dispose();

        first.ShouldNotBeSame(cached);
        second.ShouldNotBeSame(cached);
        second.ShouldNotBeSame(first);
        factory.Create(settings).ShouldBeSame(cached);
        firstNative.Received(1).Dispose();
        secondNative.DidNotReceive().Dispose();
        cachedNative.DidNotReceive().Dispose();
    }
}
