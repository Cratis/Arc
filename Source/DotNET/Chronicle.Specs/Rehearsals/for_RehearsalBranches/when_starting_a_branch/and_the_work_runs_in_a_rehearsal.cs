// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Branches;

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalBranches.when_starting_a_branch;

public class and_the_work_runs_in_a_rehearsal : given.all_dependencies
{
    RehearsalBranches _branches;

    void Establish() => _branches = BranchesFor(EventStoreIn("acme~staging"));

    async Task Because() => await _branches.Start("Simulation", "simulation-1", _lease, ["pricing"]);

    [Fact]
    void should_start_a_branch_of_the_rehearsal_in_the_production_namespace() => _productionBranches.Received(1).Start(
        new BranchName("Simulation"),
        new BranchId("simulation-1"),
        new RehearsalName("Staging"),
        _lease,
        Arg.Any<IEnumerable<string>?>(),
        Arg.Any<CancellationToken>());
}
