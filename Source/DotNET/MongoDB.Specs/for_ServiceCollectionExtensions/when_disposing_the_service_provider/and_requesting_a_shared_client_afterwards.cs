// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_disposing_the_service_provider;

public class and_requesting_a_shared_client_afterwards : given.hosts_with_mongodb
{
    IMongoDBClientFactory _factory;
    Exception _exception;

    async Task Establish()
    {
        var host = CreateHost();
        _factory = host.GetRequiredService<IMongoDBClientFactory>();
        _factory.Create(_settings);
        await host.DisposeAsync();
    }

    void Because() => _exception = Catch.Exception(() => _factory.Create(_settings));

    [Fact] void should_refuse() => _exception.ShouldBeOfExactType<ObjectDisposedException>();
}
