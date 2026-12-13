// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Switching;

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection;

public class when_rehearsal_switching_is_not_allowed : given.a_rehearsal_selection
{
    SelectableRehearsals _result;

    void Establish() => _options.Switching.AllowRehearsalSwitching = false;

    async Task Because() => _result = await _selection.For(_caller, "Staging");

    [Fact] void should_list_no_rehearsals() => _result.Rehearsals.ShouldBeEmpty();
    [Fact] void should_report_that_switching_is_not_allowed() => _result.Refusal.ShouldEqual("switching-not-allowed");
    [Fact] void should_not_offer_the_confirmation_endpoint() => RehearsalSelection.IsOffered(new SwitchingOptions()).ShouldBeFalse();
}
