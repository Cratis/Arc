// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.given;

namespace Cratis.Arc.Queries.for_ClientObservableSSE.when_handling_connection;

public class and_emissions_overlap : a_paged_observable_connection
{
    long[] _totals;

    async Task Because() => _totals = await CaptureTotalsOfOverlappingEmissions(useSse: true);

    [Fact] void should_send_each_page_with_its_own_total() => _totals.ShouldEqual([31L, 47L, 53L]);
}
