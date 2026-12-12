// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Rehearsals;
using Cratis.Arc.Switching;

namespace Cratis.Arc.Auditing.for_RequestAudit;

public class when_a_development_host_accepts_a_rehearsal_with_overrides : given.an_admitted_request
{
    async Task Because() => await InTenant(() => RequestAudit.Admitted(
        _request,
        new(new RehearsalDefinition("Staging", string.Empty, [], [], RehearsalChronicleSettings.Default), "v1.0123456789abcdef.AQ", AvailabilityOverridePermission.Widen, RehearsalTrust.Development)));

    [Fact] void should_audit_the_accepted_context_and_the_override_use() => _recorded.Select(_ => _.Action).ShouldContainOnly(AuditAction.NonDefaultContextAccepted, AuditAction.AvailabilityOverridesUsed);
    [Fact] void should_audit_for_the_caller() => _recorded.TrueForAll(_ => _.Subject == "alice").ShouldBeTrue();
    [Fact] void should_audit_in_the_tenant() => _recorded.TrueForAll(_ => _.Tenant == "acme").ShouldBeTrue();
    [Fact] void should_tag_the_span_with_the_tenant() => _activity.GetTagItem(AuditTelemetry.Tenant).ShouldEqual("acme");
    [Fact] void should_tag_the_span_with_the_rehearsal() => _activity.GetTagItem(AuditTelemetry.Rehearsal).ShouldEqual("Staging");
    [Fact] void should_tag_the_span_as_elevated() => _activity.GetTagItem(AuditTelemetry.SelectionElevated).ShouldEqual(true);
}
