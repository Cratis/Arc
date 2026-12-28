// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_disposing_the_service_provider;

public class with_a_shared_client : given.hosts_with_mongodb
{
    ServiceProvider _host;
    ServiceProvider _otherHost;
    IMongoClient _owned;
    IMongoClient _clientOfOtherHost;
    ClusterId _sharedCluster;

    void Establish()
    {
        _host = CreateHost();
        _otherHost = CreateHost();
        _sharedCluster = _host.GetRequiredService<IMongoDBClientFactory>().Create(_settings).Cluster.ClusterId;
        _owned = _host.GetRequiredService<IMongoDBOwnedClientFactory>().CreateOwned(_settings);
        _clientOfOtherHost = _otherHost.GetRequiredService<IMongoDBClientFactory>().Create(_settings);
    }

    async Task Because() => await _host.DisposeAsync();

    [Fact] void should_close_only_the_shared_client_of_the_host() => _closedClusters.ShouldContainOnly(_sharedCluster);
    [Fact] void should_keep_caller_owned_clients_usable() => _owned.GetDatabase("db").ShouldNotBeNull();
    [Fact] void should_keep_the_equal_client_of_another_host_usable() => _clientOfOtherHost.GetDatabase("db").ShouldNotBeNull();

    async Task Destroy()
    {
        _owned.Dispose();
        await _otherHost.DisposeAsync();
    }
}
