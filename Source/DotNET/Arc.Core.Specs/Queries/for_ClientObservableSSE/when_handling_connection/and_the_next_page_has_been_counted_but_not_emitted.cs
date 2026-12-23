// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.given;

namespace Cratis.Arc.Queries.for_ClientObservableSSE.when_handling_connection;

public class and_the_next_page_has_been_counted_but_not_emitted : a_paged_observable_connection
{
    long _total;

    async Task Because() => _total = await CaptureTotalOfReplayedPage(useSse: true, total: 31, nextTotal: 47);

    [Fact] void should_send_the_replayed_page_with_its_own_total() => _total.ShouldEqual(31L);
}
