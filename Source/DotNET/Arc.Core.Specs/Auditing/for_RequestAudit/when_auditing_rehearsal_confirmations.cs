// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Auditing.for_RequestAudit;

public class when_auditing_rehearsal_confirmations : given.an_admitted_request
{
    readonly Dictionary<string, string> _query = [];

    void Establish() => _request.Query.Returns(_query);

    async Task Because()
    {
        var selectable = new SelectableRehearsals(["Staging"], "narrow");
        await Confirm(SelectionPurpose.Select, "staging", selectable);
        await Confirm(SelectionPurpose.Select, "Demo", selectable with { Refusal = "not-available" });
        await Confirm(SelectionPurpose.Revalidate, "Staging", selectable);
        await Confirm(SelectionPurpose.Revalidate, "Demo", selectable);
        await Confirm(SelectionPurpose.Select, "not a name!", selectable);
    }

    [Fact]
    void should_audit_selections_and_only_refused_revalidations() => _recorded.Select(_ => _.Action).ShouldContainOnly(
        AuditAction.RehearsalSelectionConfirmed,
        AuditAction.RehearsalSelectionRefused,
        AuditAction.RehearsalRevalidationRefused,
        AuditAction.RehearsalSelectionRefused);

    [Fact] void should_carry_no_refusal_for_a_confirmed_selection() => _recorded[0].Refusal.ShouldBeNull();
    [Fact] void should_carry_the_refusal_of_a_refused_selection() => _recorded[1].Refusal.ShouldEqual("not-available");
    [Fact] void should_not_record_a_value_that_is_not_a_rehearsal_name() => _recorded[^1].Rehearsal.ShouldBeNull();

    async Task Confirm(SelectionPurpose purpose, string rehearsal, SelectableRehearsals selectable)
    {
        _query["rehearsal"] = rehearsal;
        await RehearsalSelectionEndpointMapper.Audit(_request, purpose, selectable);
    }
}
