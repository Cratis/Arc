// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Rehearsals.ReadModels;

namespace Cratis.Arc.EntityFrameworkCore.Overlays.for_ChronicleEntityFrameworkCoreReadModelTombstones;

public class when_getting_what_a_branch_of_a_rehearsal_removed : given.chronicle_databases_in_sqlite
{
    IReadOnlyCollection<string> _branch;
    IReadOnlyCollection<string> _rehearsal;

    void Establish()
    {
        RecordTombstone("chronicle+es+bank+Default~staging.db", "BranchTombstones~hrjj3msa7y", "staging~hrjj3msa7y", "a1");
        RecordTombstone("chronicle+es+bank+Default~staging.db", "BranchTombstones", "staging", "a2");
    }

    async Task Because()
    {
        var rehearsal = new RehearsalName("Staging");
        _branch = await _tombstones.GetRemoved(_readModels, ReadModelOverlayLayer.ForBranch("hrjj3msa7y", rehearsal), "Accounts");
        _rehearsal = await _tombstones.GetRemoved(_readModels, ReadModelOverlayLayer.ForRehearsal(rehearsal), "Accounts");
    }

    [Fact] void should_read_the_branch_table_in_the_rehearsals_database() => _branch.ShouldContainOnly(["a1"]);
    [Fact] void should_read_the_rehearsal_table_in_the_rehearsals_database() => _rehearsal.ShouldContainOnly(["a2"]);
}
