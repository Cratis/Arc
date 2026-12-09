// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory;

public class when_disposing_a_native_owned_client : Specification
{
    [Fact]
    public void should_close_its_cluster_and_preserve_the_other_clients_cluster()
    {
        using var meter = new System.Diagnostics.Metrics.Meter(nameof(when_disposing_a_native_owned_client));
        var factory = new MongoDBClientFactory(
            Substitute.For<IMongoServerResolver>(),
            new Meter<IMongoClient>(meter),
            Options.Create(new MongoDBOptions { DirectConnection = true }),
            NullLogger<MongoDBClientFactory>.Instance);
        var clustersClosed = new List<ClusterClosedEvent>();
        var settings = new MongoClientSettings
        {
            ClusterConfigurator = builder => builder.Subscribe<ClusterClosedEvent>(clustersClosed.Add)
        }.Freeze();
        using var first = factory.CreateOwned(settings);
        using var second = factory.CreateOwned(settings);
        var firstCluster = first.Cluster.ClusterId;

        first.Dispose();

        clustersClosed.Select(@event => @event.ClusterId).ShouldEqual([firstCluster]);
        Assert.Throws<ObjectDisposedException>(() => first.GetDatabase("db"));
        second.GetDatabase("db").ShouldNotBeNull();
    }
}
