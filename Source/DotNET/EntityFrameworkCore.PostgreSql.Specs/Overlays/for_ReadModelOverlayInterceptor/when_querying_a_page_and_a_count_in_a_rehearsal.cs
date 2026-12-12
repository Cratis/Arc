// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.PostgreSql.Overlays.for_ReadModelOverlayInterceptor;

public class when_querying_a_page_and_a_count_in_a_rehearsal(PostgreSqlFixture fixture) : given.accounts_in_postgresql(fixture)
{
    List<Account> _page;
    int _total;

    async Task Because()
    {
        _page = await _context.Accounts.Where(_ => _.Balance > 100).OrderBy(_ => _.Name).Skip(1).Take(2).ToListAsync();
        _total = await _context.Accounts.CountAsync(_ => _.Balance > 100);
    }

    [Fact] void should_page_the_overlaid_rows() => _page.Select(_ => _.Id).ShouldContainOnly([Ids.Delta, Ids.Echo]);
    [Fact] void should_count_the_overlaid_rows() => _total.ShouldEqual(3);
}
