// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_disposing_the_service_provider;

public class and_a_service_uses_its_client_while_disposing : given.hosts_with_mongodb
{
    ServiceProvider _host;
    UsesClientWhileDisposing _service;

    void Establish()
    {
        _host = CreateHost(configureAfter: services => services.AddSingleton(sp =>
            new UsesClientWhileDisposing(sp.GetRequiredService<IMongoDBClientFactory>().Create(_settings), () => _closedClusters.Count)));
        _service = _host.GetRequiredService<UsesClientWhileDisposing>();

        // Resolving another service type of the factory afterwards must not make the client close before the service.
        _host.GetRequiredService<IMongoDBOwnedClientFactory>();
    }

    async Task Because() => await _host.DisposeAsync();

    [Fact] void should_let_the_service_use_its_client() => _service.Database.ShouldNotBeNull();
    [Fact] void should_not_have_closed_the_client_yet() => _service.ClosedClusters.ShouldEqual(0);
    [Fact] void should_close_the_client_afterwards() => _closedClusters.Count.ShouldEqual(1);

    sealed class UsesClientWhileDisposing(IMongoClient client, Func<int> closedClusters) : IDisposable
    {
        public IMongoDatabase Database { get; private set; }
        public int ClosedClusters { get; private set; } = -1;

        public void Dispose()
        {
            ClosedClusters = closedClusters();
            Database = client.GetDatabase("db");
        }
    }
}
