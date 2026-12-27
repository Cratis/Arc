// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_gives_different_names : given.an_earlier_host
{
    Type _conflictType;
    Exception? _failure;

    void Establish() => _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new CamelCaseNamingPolicy()));

    [Fact] void should_refuse_the_host() => (_failure?.GetType()).ShouldEqual(_conflictType);
    [Fact] void should_keep_the_earlier_hosts_policy() => NamingPolicy.ShouldBeSame(_earlierPolicy);
}
