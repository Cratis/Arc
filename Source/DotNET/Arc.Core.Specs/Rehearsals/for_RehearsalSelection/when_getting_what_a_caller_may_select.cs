// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Rehearsals.for_RehearsalSelection;

public class when_getting_what_a_caller_may_select : given.a_rehearsal_selection
{
    SelectableRehearsals _result;

    async Task Because() => _result = await _selection.For(_caller, "Staging");

    [Fact] void should_list_only_the_rehearsals_the_policy_allows() => _result.Rehearsals.ShouldContainOnly("Staging");
    [Fact] void should_report_the_override_permission_inside_the_asked_rehearsal() => _result.OverridePermission.ShouldEqual("narrow");
    [Fact] void should_not_report_a_refusal() => _result.Refusal.ShouldBeNull();
}
