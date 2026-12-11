// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;

namespace Cratis.Arc.Auditing.for_RequestAudit;

public class when_a_production_request_is_admitted : given.an_admitted_request
{
    async Task Because() => await RequestAudit.Admitted(_request, RehearsalContext.Production);

    [Fact] void should_audit_nothing() => _recorded.ShouldBeEmpty();
    [Fact] void should_tag_the_span_as_not_elevated() => _activity.GetTagItem(AuditTelemetry.SelectionElevated).ShouldEqual(false);
    [Fact] void should_not_tag_a_rehearsal() => _activity.GetTagItem(AuditTelemetry.Rehearsal).ShouldBeNull();
}
