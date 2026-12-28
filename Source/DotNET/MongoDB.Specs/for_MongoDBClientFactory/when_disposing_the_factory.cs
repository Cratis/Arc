// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Events;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory;

public class when_disposing_the_factory : Specification
{
    readonly List<ClusterId> _clustersClosed = [];
    System.Diagnostics.Metrics.Meter _meter;
    MongoClientSettings _settings;
    MongoDBClientFactory _factory;
    MongoDBClientFactory _otherFactory;
    IMongoClient _owned;
    IMongoClient _clientOfOtherFactory;
    ClusterId[] _sharedClusters;
    Exception _secondDisposal;
    Exception _creatingAfterDisposal;

    void Establish()
    {
        _meter = new(nameof(when_disposing_the_factory));
        _factory = CreateFactory();
        _otherFactory = CreateFactory();
        _settings = SettingsFor("first");
        _sharedClusters =
        [
            _factory.Create(_settings).Cluster.ClusterId,
            _factory.Create(SettingsFor("second")).Cluster.ClusterId
        ];
        _owned = _factory.CreateOwned(_settings);
        _clientOfOtherFactory = _otherFactory.Create(_settings);
    }

    void Because()
    {
        _factory.Dispose();
        _secondDisposal = Catch.Exception(_factory.Dispose);
        _creatingAfterDisposal = Catch.Exception(() => _factory.Create(_settings));
    }

    [Fact] void should_close_only_the_clusters_of_the_shared_clients() => _clustersClosed.ShouldContainOnly(_sharedClusters);
    [Fact] void should_keep_caller_owned_clients_usable() => _owned.GetDatabase("db").ShouldNotBeNull();
    [Fact] void should_keep_the_equal_client_of_another_factory_usable() => _clientOfOtherFactory.GetDatabase("db").ShouldNotBeNull();
    [Fact] void should_allow_being_disposed_again() => _secondDisposal.ShouldBeNull();
    [Fact] void should_refuse_to_create_shared_clients() => _creatingAfterDisposal.ShouldBeOfExactType<ObjectDisposedException>();

    void Destroy()
    {
        _owned.Dispose();
        _otherFactory.Dispose();
        _meter.Dispose();
    }

    MongoDBClientFactory CreateFactory() => new(
        Substitute.For<IMongoServerResolver>(),
        new Meter<IMongoClient>(_meter),
        Options.Create(new MongoDBOptions { DirectConnection = true }),
        NullLogger<MongoDBClientFactory>.Instance);

    MongoClientSettings SettingsFor(string applicationHost) => new()
    {
        Server = new MongoServerAddress(applicationHost),
        ClusterConfigurator = builder => builder.Subscribe<ClusterClosedEvent>(@event => _clustersClosed.Add(@event.ClusterId))
    };
}
