// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_MongoDBReadModelForCommandResolver;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_cannot_name_a_read_model : given.an_earlier_host
{
    Exception? _failure;

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new PartialNamingPolicy()));

    [Fact] void should_start_the_host() => _failure.ShouldBeNull();

    sealed class PartialNamingPolicy : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        protected override string GetReadModelNameImplementation(Type readModelType) =>
            readModelType == typeof(Customer)
                ? throw new NotSupportedException("Customer is not stored in MongoDB")
                : base.GetReadModelNameImplementation(readModelType);

        /// <inheritdoc/>
        protected override string GetPropertyNameImplementation(string name) =>
            name == nameof(Customer.Name)
                ? throw new NotSupportedException("Name is not stored in MongoDB")
                : base.GetPropertyNameImplementation(name);
    }
}
