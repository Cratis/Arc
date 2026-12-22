// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_a_policy_that_only_renames_user_id : isolated_mongodb_defaults
{
    Type _conflictType;
    Exception? _failure;

    void Establish()
    {
        _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));
        AddCratisMongoDB(new DefaultNamingPolicy());
    }

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new UserIdNamingPolicy()));

    [Fact] void should_refuse_the_policy_that_changes_the_user_id_field_name() => (_failure?.GetType()).ShouldEqual(_conflictType);

    sealed class UserIdNamingPolicy : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        protected override string GetPropertyNameImplementation(string name) => name == "UserId" ? "user_id" : name;
    }
}
