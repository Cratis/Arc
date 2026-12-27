// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class without_a_policy_after_a_camel_case_host : isolated_mongodb_defaults
{
    INamingPolicy _earlierPolicy;
    INamingPolicy _resolvedPolicy;

    void Establish()
    {
        _earlierPolicy = new CamelCaseNamingPolicy();
        AddCratisMongoDB(_earlierPolicy);
    }

    void Because()
    {
        using var services = AddCratisMongoDB().BuildServiceProvider();
        _resolvedPolicy = services.GetRequiredService<INamingPolicy>();
    }

    [Fact] void should_adopt_the_earlier_hosts_policy() => _resolvedPolicy.ShouldBeSame(_earlierPolicy);
}
