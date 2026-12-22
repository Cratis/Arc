// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBReadModelForCommandResolver;
using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb;

public class with_a_policy_that_does_not_support_a_discovered_read_model : isolated_mongodb_defaults
{
    Exception? _failure;

    void Establish() => AddCratisMongoDB(new DefaultNamingPolicy());

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new PartialNamingPolicy()));

    [Fact] void should_start_the_host() => _failure.ShouldBeNull();

    sealed class PartialNamingPolicy : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        protected override string GetReadModelNameImplementation(Type readModelType) =>
            readModelType == typeof(Customer)
                ? throw new NotSupportedException("Customer is not stored in MongoDB")
                : base.GetReadModelNameImplementation(readModelType);
    }
}
