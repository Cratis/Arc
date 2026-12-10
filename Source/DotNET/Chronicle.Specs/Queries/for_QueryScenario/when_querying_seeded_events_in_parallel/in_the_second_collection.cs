// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_querying_seeded_events_in_parallel;

[Collection(nameof(in_the_second_collection))]
public class in_the_second_collection : given.a_query_for_the_same_account
{
    QueryResult _result = default!;

    void Establish() => Seed();

    async Task Because() => _result = await Query(nameof(ParallelAccount.ByAlternativeId));

    [Fact] void should_read_its_own_account() => ((_result.Data as ParallelAccount)?.AccountId).ShouldEqual(AccountId);
}
