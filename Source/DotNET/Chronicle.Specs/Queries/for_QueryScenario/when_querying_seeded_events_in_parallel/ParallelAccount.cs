// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_querying_seeded_events_in_parallel;

[ReadModel]
[FromEvent<ParallelAccountChanged>]
public record ParallelAccount(ParallelAccountId AccountId)
{
    [Authorize(Policy = nameof(AllowGuestPolicy))]
    public static Task<ParallelAccount> ById(IReadModels readModels, ParallelAccountId accountId) =>
        readModels.GetInstanceById<ParallelAccount>((EventSourceId)accountId);

    [Authorize(Policy = nameof(AllowGuestPolicy))]
    public static Task<ParallelAccount> ByAlternativeId(IReadModels readModels, ParallelAccountId accountId) =>
        readModels.GetInstanceById<ParallelAccount>((EventSourceId)accountId);
}
