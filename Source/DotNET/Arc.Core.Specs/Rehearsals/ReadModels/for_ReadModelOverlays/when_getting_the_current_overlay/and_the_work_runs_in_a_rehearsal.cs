// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.ReadModels.for_ReadModelOverlays.when_getting_the_current_overlay;

public class and_the_work_runs_in_a_rehearsal : Specification
{
    ReadModelOverlays _overlays;
    ReadModelOverlay _overlay;

    void Establish()
    {
        var rehearsals = Substitute.For<IRehearsalAccessor>();
        var staging = new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default);
        rehearsals.Current.Returns(new RehearsalContext(staging, null, AvailabilityOverridePermission.None, RehearsalTrust.Scope));
        _overlays = new(rehearsals);
    }

    void Because() => _overlay = _overlays.Current;

    [Fact] void should_read_the_rehearsal_on_top_of_production() => _overlay.ShouldEqual(new ReadModelOverlay([new ReadModelOverlayLayer("staging", null)], null));
}
