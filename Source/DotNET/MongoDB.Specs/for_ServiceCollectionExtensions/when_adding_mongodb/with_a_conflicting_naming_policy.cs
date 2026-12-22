// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_a_conflicting_naming_policy : isolated_mongodb_defaults
{
    INamingPolicy _originalPolicy;
    Type _conflictType;
    Exception? _failure;
    INamingPolicy _policyAfterRefusal;

    void Establish()
    {
        _originalPolicy = new DefaultNamingPolicy();
        _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));
        AddCratisMongoDB(_originalPolicy);
    }

    void Because()
    {
        _failure = Catch.Exception(() => AddCratisMongoDB(new DefaultNamingPolicy(pluralizeReadModelNames: false)));
        _policyAfterRefusal = NamingPolicy;
    }

    [Fact] void should_refuse_the_conflicting_policy() => (_failure?.GetType()).ShouldEqual(_conflictType);
    [Fact] void should_leave_the_process_wide_policy_unchanged() => _policyAfterRefusal.ShouldBeSame(_originalPolicy);
}
