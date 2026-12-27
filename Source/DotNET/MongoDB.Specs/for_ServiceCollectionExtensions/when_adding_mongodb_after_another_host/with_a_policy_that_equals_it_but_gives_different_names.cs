// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.given;
using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_equals_it_but_gives_different_names : isolated_mongodb_defaults
{
    Type _conflictType;
    Exception? _failure;

    void Establish()
    {
        _conflictType = GetIsolatedType(typeof(MongoDBNamingPolicyConflict));
        AddCratisMongoDB(new PrefixedNamingPolicy("first"));
    }

    void Because() => _failure = Catch.Exception(() => AddCratisMongoDB(new PrefixedNamingPolicy("second")));

    [Fact] void should_refuse_the_host() => (_failure?.GetType()).ShouldEqual(_conflictType);

    sealed class PrefixedNamingPolicy(string prefix) : DefaultNamingPolicy
    {
        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is PrefixedNamingPolicy;

        /// <inheritdoc/>
        public override int GetHashCode() => 0;

        /// <inheritdoc/>
        protected override string GetReadModelNameImplementation(Type readModelType) =>
            $"{prefix}-{base.GetReadModelNameImplementation(readModelType)}";
    }
}
