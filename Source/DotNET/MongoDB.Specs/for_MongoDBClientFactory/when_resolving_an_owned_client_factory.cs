// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_MongoDBClientFactory;

public class when_resolving_an_owned_client_factory : Specification
{
    [Fact]
    public void should_share_the_singleton_with_the_cached_factory()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddCratisArcMeter();
        services.AddCratisMongoDB(options =>
        {
            options.Server = "mongodb://localhost:27017";
            options.Database = "db";
        });
        services.AddBindingsByConvention();
        using var provider = services.BuildServiceProvider();

        var owned = provider.GetRequiredService<IMongoDBOwnedClientFactory>();

        owned.ShouldBeSame(provider.GetRequiredService<IMongoDBClientFactory>());
    }
}
