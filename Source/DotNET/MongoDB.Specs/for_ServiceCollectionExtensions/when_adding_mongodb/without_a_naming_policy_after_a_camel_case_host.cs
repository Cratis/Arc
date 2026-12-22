// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class without_a_naming_policy_after_a_camel_case_host : isolated_mongodb_defaults
{
    INamingPolicy _originalPolicy;
    INamingPolicy _resolvedPolicy;

    void Establish()
    {
        _originalPolicy = new CamelCaseNamingPolicy();
        AddCratisMongoDB(_originalPolicy);
    }

    void Because()
    {
        using var services = AddCratisMongoDB().BuildServiceProvider();
        _resolvedPolicy = services.GetRequiredService<INamingPolicy>();
    }

    [Fact] void should_resolve_the_first_hosts_policy() => _resolvedPolicy.ShouldBeSame(_originalPolicy);
}
