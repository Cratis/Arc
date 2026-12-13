// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor;

public class when_querying_with_raw_sql_in_a_rehearsal : given.accounts_in_production_and_a_rehearsal
{
    List<Account> _accounts;

    async Task Because() => _accounts = await _context.Accounts.FromSqlRaw("SELECT * FROM \"Accounts\" ").ToListAsync();

    [Fact] void should_read_production_as_written() => _accounts.Select(_ => _.Id).ShouldContainOnly(["a1", "a2", "a3", "a5"]);
}
