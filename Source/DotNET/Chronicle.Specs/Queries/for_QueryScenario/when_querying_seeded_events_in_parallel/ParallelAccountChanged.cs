// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Queries.for_QueryScenario.when_querying_seeded_events_in_parallel;

[EventType]
public record ParallelAccountChanged(ParallelAccountId AccountId);
