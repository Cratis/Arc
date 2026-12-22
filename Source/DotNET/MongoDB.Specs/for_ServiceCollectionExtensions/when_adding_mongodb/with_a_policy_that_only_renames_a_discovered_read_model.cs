// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBReadModelForCommandResolver;
using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_a_policy_that_only_renames_a_discovered_read_model : isolated_mongodb_defaults
{
    Type _conflictType;
    Exception? _failure;

    void Establish()
    {
        _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));
        AddCratisMongoDB(new DefaultNamingPolicy());
    }

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new CustomerNamingPolicy()));

    [Fact] void should_refuse_the_policy_that_changes_the_collection_name() => (_failure?.GetType()).ShouldEqual(_conflictType);

    sealed class CustomerNamingPolicy : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        protected override string GetReadModelNameImplementation(Type readModelType) =>
            readModelType == typeof(Customer) ? "renamed_customers" : base.GetReadModelNameImplementation(readModelType);
    }
}
