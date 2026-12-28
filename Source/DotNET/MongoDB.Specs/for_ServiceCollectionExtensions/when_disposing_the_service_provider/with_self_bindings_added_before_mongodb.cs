// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_disposing_the_service_provider;

public class with_self_bindings_added_before_mongodb : given.hosts_with_mongodb
{
    ServiceProvider _host;
    ClusterId _sharedCluster;

    void Establish()
    {
        _host = CreateHost(configureBefore: services => services.AddBindingsByConvention().AddSelfBindings());
        _sharedCluster = _host.GetRequiredService<IMongoDBClientFactory>().Create(_settings).Cluster.ClusterId;
    }

    async Task Because() => await _host.DisposeAsync();

    [Fact] void should_close_the_shared_client() => _closedClusters.ShouldContainOnly(_sharedCluster);
}
