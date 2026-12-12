// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor.when_querying_in_a_rehearsal;

public class a_page : given.accounts_in_production_and_a_rehearsal
{
    List<Account> _page;

    async Task Because() => _page = await _context.Accounts
        .Where(_ => _.Balance > 100)
        .OrderBy(_ => _.Name)
        .Skip(1)
        .Take(2)
        .ToListAsync();

    [Fact] void should_filter_sort_and_page_the_overlaid_rows() => _page.Select(_ => _.Id).ShouldContainOnly(["a4", "a5"]);
    [Fact] void should_read_the_row_the_rehearsal_added() => _page[0].Name.ShouldEqual("Delta");
}
