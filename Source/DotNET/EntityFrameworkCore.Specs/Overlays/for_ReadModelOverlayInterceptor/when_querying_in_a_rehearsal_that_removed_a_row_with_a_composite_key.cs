// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ReadModelOverlayInterceptor;

public class when_querying_in_a_rehearsal_that_removed_a_row_with_a_composite_key : given.composite_keyed_positions_in_production_and_a_rehearsal
{
    List<Position> _positions;

    async Task Because() => _positions = await _context.Positions.ToListAsync();

    [Fact] void should_not_read_the_removed_row() => _positions.Select(_ => _.Id).ShouldContainOnly(["acme_1"]);
}
