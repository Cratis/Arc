// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Serialization;

namespace Cratis.Arc.MongoDB.for_ServiceCollectionExtensions.when_adding_mongodb_after_another_host;

public class with_a_policy_that_gives_the_same_names : given.an_earlier_host
{
    async Task Because() => await StartNamingPolicyWarnings(AddCratisMongoDB(new DefaultNamingPolicy()));

    [Fact] void should_not_warn() => _warnings.ShouldBeEmpty();
}
