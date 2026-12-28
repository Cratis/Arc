// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Events;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_disposing_the_service_provider.given;

public class hosts_with_mongodb : Specification
{
    protected readonly ConcurrentQueue<ClusterId> _closedClusters = [];
    protected MongoClientSettings _settings;

    void Establish() => _settings = new()
    {
        Server = new MongoServerAddress("localhost"),
        ClusterConfigurator = builder => builder.Subscribe<ClusterClosedEvent>(@event => _closedClusters.Enqueue(@event.ClusterId))
    };

    protected static ServiceProvider CreateHost(Action<IServiceCollection>? configureBefore = null, Action<IServiceCollection>? configureAfter = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddCratisArcMeter();
        configureBefore?.Invoke(services);
        services.AddCratisMongoDB(options =>
        {
            options.Server = "mongodb://localhost:27017";
            options.Database = "db";
            options.DirectConnection = true;
        });
        configureAfter?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
