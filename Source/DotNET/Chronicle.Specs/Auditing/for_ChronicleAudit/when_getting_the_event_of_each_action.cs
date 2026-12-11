// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;

namespace Cratis.Arc.Chronicle.Auditing.for_ChronicleAudit;

public class when_getting_the_event_of_each_action
{
    [Fact]
    public void should_have_an_event_named_like_each_audited_action() =>
        Enum.GetValues<AuditAction>()
            .Where(_ => _ != AuditAction.None)
            .All(action => ChronicleAudit.ToEvent(new(action, null, null, null)).GetType().Name == action.ToString())
            .ShouldBeTrue();

    [Fact]
    public void should_record_absent_values_as_empty() =>
        ChronicleAudit.ToEvent(new(AuditAction.AvailabilityOverridesUsed, null, null, null)).ShouldEqual(new AvailabilityOverridesUsed(string.Empty, string.Empty, string.Empty));
}
