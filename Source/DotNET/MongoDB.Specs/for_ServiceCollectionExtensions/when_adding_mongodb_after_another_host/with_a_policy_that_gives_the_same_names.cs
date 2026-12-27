// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_gives_the_same_names : given.an_earlier_host
{
    INamingPolicy _resolvedPolicy;

    void Because()
    {
        using var services = AddCratisMongoDB(new DefaultNamingPolicy()).BuildServiceProvider();
        _resolvedPolicy = services.GetRequiredService<INamingPolicy>();
    }

    [Fact] void should_use_the_earlier_hosts_policy() => _resolvedPolicy.ShouldBeSame(_earlierPolicy);
}
