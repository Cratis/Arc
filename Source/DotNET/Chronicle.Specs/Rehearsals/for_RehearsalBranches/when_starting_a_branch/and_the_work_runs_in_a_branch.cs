// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Rehearsals.for_RehearsalBranches.when_starting_a_branch;

public class and_the_work_runs_in_a_branch : given.all_dependencies
{
    RehearsalBranches _branches;
    Exception? _error;

    void Establish() => _branches = BranchesFor(EventStoreIn("acme~main~abcdefghij"));

    async Task Because() => _error = await Catch.Exception(() => _branches.Start("Simulation", "simulation-2", _lease));

    [Fact] void should_refuse_a_branch_on_a_branch() => _error.ShouldBeOfExactType<BranchCannotStartInABranch>();
}
