// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection;

public class when_asking_for_a_rehearsal_that_is_not_available : given.a_rehearsal_selection
{
    SelectableRehearsals _result;

    async Task Because() => _result = await _selection.For(_caller, "Demo");

    [Fact] void should_report_that_it_is_not_available() => _result.Refusal.ShouldEqual("not-available");
    [Fact] void should_give_no_override_permission() => _result.OverridePermission.ShouldEqual("none");
}
