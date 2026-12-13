// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.SqlServer.Overlays.for_ReadModelOverlayInterceptor;

[Collection(SqlServerCollection.Name)]
public class when_querying_a_page_and_a_count_in_a_rehearsal(SqlServerFixture fixture) : given.accounts_in_sql_server(fixture)
{
    List<Account> _page;
    int _total;
    Account? _removed;

    async Task Because()
    {
        _page = await _context.Accounts.Where(_ => _.Balance > 100).OrderBy(_ => _.Name).Skip(1).Take(2).ToListAsync();
        _total = await _context.Accounts.CountAsync(_ => _.Balance > 100);
        _removed = await _context.Accounts.SingleOrDefaultAsync(_ => _.Id == Ids.Charlie);
    }

    [Fact] void should_page_the_overlaid_rows() => _page.Select(_ => _.Id).ShouldContainOnly([Ids.Delta, Ids.Echo]);
    [Fact] void should_count_the_overlaid_rows() => _total.ShouldEqual(3);
    [Fact] void should_not_read_the_row_the_rehearsal_removed() => _removed.ShouldBeNull();
}
