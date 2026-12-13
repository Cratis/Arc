// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleEntityFrameworkCoreReadModelTombstones;

public class when_getting_what_a_branch_of_production_removed : given.chronicle_databases_in_sqlite
{
    IReadOnlyCollection<string> _removed;

    void Establish() => RecordTombstone("chronicle+es+bank+Default.db", "BranchTombstones~hrjj3msa7y", "hrjj3msa7y", "a1");

    async Task Because() => _removed = await _tombstones.GetRemoved(_readModels, ReadModelOverlayLayer.ForBranch("hrjj3msa7y", null), "Accounts");

    [Fact] void should_read_the_branch_table_in_productions_database() => _removed.ShouldContainOnly(["a1"]);
}
