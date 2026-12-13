// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor;

public class when_querying_in_a_rehearsal_without_a_table : given.accounts_in_production_and_a_rehearsal
{
    int _count;

    void Establish()
    {
        _overlays.Current.Returns(ReadModelOverlay.ForRehearsal(new RehearsalName("Demo")));
        _tombstones.GetRemoved(Arg.Any<DbConnection>(), ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Demo")), "Accounts", Arg.Any<CancellationToken>()).Returns([]);
    }

    async Task Because() => _count = await _context.Accounts.CountAsync();

    [Fact] void should_read_production() => _count.ShouldEqual(4);
}
