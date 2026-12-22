// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_gives_different_names : given.an_earlier_host
{
    INamingPolicy _policy;

    void Establish() => _policy = new CamelCaseNamingPolicy();

    async Task Because() => await StartNamingPolicyWarnings(AddCratisMongoDB(_policy));

    [Fact] void should_still_use_the_new_policy() => NamingPolicy.ShouldBeSame(_policy);
    [Fact] void should_warn_once() => _warnings.Count.ShouldEqual(1);
    [Fact] void should_name_the_replaced_policy() => _warnings[0].ShouldContain(typeof(DefaultNamingPolicy).FullName!);
    [Fact] void should_name_the_new_policy() => _warnings[0].ShouldContain(typeof(CamelCaseNamingPolicy).FullName!);
}
