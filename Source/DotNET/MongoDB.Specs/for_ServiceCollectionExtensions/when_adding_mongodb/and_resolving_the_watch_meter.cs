// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class and_resolving_the_watch_meter : Specification
{
    IMeter<MongoDBWatcher>? _meter;

    void Because()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cratis:MongoDB:Server"] = "mongodb://localhost:27017",
            ["Cratis:MongoDB:Database"] = "db"
        }).Build());
        services.AddLogging();
        services.AddCratisArcMeter();
        services.AddCratisMongoDB();
        using var provider = services.BuildServiceProvider();
        _meter = provider.GetService<IMeter<MongoDBWatcher>>();
    }

    [Fact] void should_register_the_watch_meter() => _meter.ShouldNotBeNull();
}
