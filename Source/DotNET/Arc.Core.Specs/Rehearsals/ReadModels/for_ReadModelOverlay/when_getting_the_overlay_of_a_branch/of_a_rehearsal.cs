// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels.for_ReadModelOverlay.when_getting_the_overlay_of_a_branch;

public class of_a_rehearsal : Specification
{
    ReadModelOverlay _overlay;

    void Because() => _overlay = ReadModelOverlay.ForBranch("simulation-1", new RehearsalName("Staging"), 42);

    [Fact] void should_read_the_branch_then_the_rehearsal() => _overlay.Suffixes.ShouldContainOnly(["staging~hrjj3msa7y", "staging"]);
    [Fact] void should_see_the_rehearsal_live() => _overlay.ForkPoint.ShouldBeNull();
}
