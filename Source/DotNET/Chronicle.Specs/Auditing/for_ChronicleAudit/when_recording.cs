// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Auditing;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Auditing.for_ChronicleAudit;

public class when_recording : Specification
{
    IAudit _inner;
    IEventStore _eventStore;
    IEventLog _eventLog;
    AuditRecord _record;

    void Establish()
    {
        _inner = Substitute.For<IAudit>();
        _eventLog = Substitute.For<IEventLog>();
        _eventStore = Substitute.For<IEventStore>();
        _eventStore.EventLog.Returns(_eventLog);
        _record = new(AuditAction.RehearsalSelectionConfirmed, "alice", "acme", "Staging", "narrow");
    }

    async Task Because() => await new ChronicleAudit(_inner, _eventStore).Record(_record);

    [Fact] void should_record_like_the_default() => _inner.Received(1).Record(_record);

    [Fact]
    void should_append_the_action_as_an_event_for_the_caller() => _eventLog.Received(1).Append(
        new EventSourceId("alice"),
        new RehearsalSelectionConfirmed("acme", "Staging", "narrow"),
        Arg.Any<EventStreamType?>(),
        Arg.Any<EventStreamId?>(),
        Arg.Any<EventSourceType?>(),
        Arg.Any<CorrelationId?>(),
        Arg.Any<IEnumerable<string>?>(),
        Arg.Any<ConcurrencyScope?>());
}
