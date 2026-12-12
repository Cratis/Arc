// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.ReadModels.for_ReadModelOverlays.when_getting_the_current_overlay;

public class and_a_branch_is_entered : Specification
{
    ReadModelOverlays _overlays;
    ReadModelOverlay _branch;
    ReadModelOverlay _inside;
    ReadModelOverlay _after;

    void Establish()
    {
        var rehearsals = Substitute.For<IRehearsalAccessor>();
        rehearsals.Current.Returns(RehearsalContext.Production);
        _overlays = new(rehearsals);
        _branch = ReadModelOverlay.ForBranch("simulation-1", null, 42);
    }

    void Because()
    {
        using (_overlays.Enter(_branch))
        {
            _inside = _overlays.Current;
        }

        _after = _overlays.Current;
    }

    [Fact] void should_read_through_the_branch() => _inside.ShouldEqual(_branch);
    [Fact] void should_read_production_after_leaving_it() => _after.IsProduction.ShouldBeTrue();
}
