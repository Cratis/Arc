// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleEntityFrameworkCoreReadModelTombstones;

public class when_getting_what_a_rehearsal_chronicle_has_not_prepared_removed : given.chronicle_databases_in_sqlite
{
    IReadOnlyCollection<string> _removed;

    async Task Because() => _removed = await _tombstones.GetRemoved(_readModels, ReadModelOverlayLayer.ForRehearsal(new RehearsalName("Staging")), "Accounts");

    [Fact] void should_find_nothing_removed() => _removed.ShouldBeEmpty();
}
