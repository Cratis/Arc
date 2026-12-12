// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels.for_ReadModelOverlay.when_getting_the_overlay_of_a_branch;

public class of_production : Specification
{
    ReadModelOverlay _overlay;

    void Because() => _overlay = ReadModelOverlay.ForBranch("simulation-1", null, 42);

    [Fact] void should_read_the_branch_by_the_suffix_chronicle_derives_from_its_identifier() => _overlay.Suffixes.ShouldContainOnly(["hrjj3msa7y"]);
    [Fact] void should_read_production_at_the_fork_point() => _overlay.ForkPoint.ShouldEqual((ulong?)42);
}
