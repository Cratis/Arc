// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor.when_querying_in_a_rehearsal;

public class a_count : given.accounts_in_production_and_a_rehearsal
{
    int _total;
    int _aboveHundred;

    async Task Because()
    {
        _total = await _context.Accounts.CountAsync();
        _aboveHundred = await _context.Accounts.CountAsync(_ => _.Balance > 100);
    }

    [Fact] void should_count_each_row_once_without_what_the_rehearsal_removed() => _total.ShouldEqual(4);
    [Fact] void should_count_on_what_the_rehearsal_has() => _aboveHundred.ShouldEqual(3);
}
