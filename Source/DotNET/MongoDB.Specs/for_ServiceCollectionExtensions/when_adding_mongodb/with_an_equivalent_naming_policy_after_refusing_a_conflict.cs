// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_an_equivalent_naming_policy_after_refusing_a_conflict : isolated_mongodb_defaults
{
    INamingPolicy _originalPolicy;
    INamingPolicy _policyAfterStartup;

    void Establish()
    {
        _originalPolicy = new DefaultNamingPolicy();
        AddCratisMongoDB(_originalPolicy);
        Catch.Exception(() => AddCratisMongoDB(new CamelCaseNamingPolicy()));
        NamingPolicy = new CamelCaseNamingPolicy();
    }

    void Because()
    {
        AddCratisMongoDB(new DefaultNamingPolicy());
        _policyAfterStartup = NamingPolicy;
    }

    [Fact] void should_retain_the_original_policy_when_the_next_host_starts() => _policyAfterStartup.ShouldBeSame(_originalPolicy);
}
