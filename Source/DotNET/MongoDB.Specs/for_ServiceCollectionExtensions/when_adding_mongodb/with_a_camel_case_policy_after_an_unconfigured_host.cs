// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_a_camel_case_policy_after_an_unconfigured_host : isolated_mongodb_defaults
{
    Type _conflictType;
    Exception? _failure;

    void Establish()
    {
        _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));
        AddCratisMongoDB();
    }

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new CamelCaseNamingPolicy()));

    [Fact] void should_refuse_the_policy_that_conflicts_with_the_default() => (_failure?.GetType()).ShouldEqual(_conflictType);
}
