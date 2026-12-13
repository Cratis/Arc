// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;

namespace Cratis.Arc.Chronicle.Auditing.for_ChronicleAudit;

public class when_recording_a_refused_selection : Specification
{
    object _event;

    void Because() => _event = ChronicleAudit.ToEvent(new(AuditAction.RehearsalSelectionRefused, "alice", "acme", "Staging", "none", "not-available"));

    [Fact] void should_carry_the_refusal() => _event.ShouldEqual(new RehearsalSelectionRefused("acme", "Staging", "none", "not-available"));
}
