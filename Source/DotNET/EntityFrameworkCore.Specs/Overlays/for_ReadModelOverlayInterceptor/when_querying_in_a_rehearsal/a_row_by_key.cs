// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor.when_querying_in_a_rehearsal;

public class a_row_by_key : given.accounts_in_production_and_a_rehearsal
{
    Account? _changed;
    Account? _removed;

    async Task Because()
    {
        _changed = await _context.Accounts.SingleOrDefaultAsync(_ => _.Id == "a2");
        _removed = await _context.Accounts.SingleOrDefaultAsync(_ => _.Id == "a3");
    }

    [Fact] void should_read_the_rehearsal_version_of_a_changed_row() => _changed!.Balance.ShouldEqual(10);
    [Fact] void should_not_read_a_row_the_rehearsal_removed() => _removed.ShouldBeNull();
}
