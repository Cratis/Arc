// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class schedules_with_the_command_stream_id_and_subject : given.a_definition_routed_events_with_schedules_handler
{
    static readonly EventStreamId _eventStreamId = new("2026-12");
    static readonly Subject _subject = new("customer-42");
    EventSourceId _other;

    void Establish()
    {
        _commandContext.Values[WellKnownCommandContextKeys.EventStreamId] = _eventStreamId;
        _commandContext.Values[WellKnownCommandContextKeys.Subject] = _subject;
    }

    async Task Because()
    {
        _other = EventSourceId.New();
        await _handler.Handle(_commandContext, new object[]
        {
            new TrialGranted(14),
            new ScheduledAppend("own", _due, new TrialExpired("own")),
            new ScheduledAppend("named-own", _due, new TrialExpired("named-own"), _eventSourceId),
            new ScheduledAppend("typed-own", _due, new TrialExpired("typed-own"), new AccountId(_eventSourceId.Value)),
            new ScheduledAppend("other", _due, new TrialExpired("other"), _other)
        });
    }

    EventForEventSourceId ScheduledFor(string key) => _schedules.Single(_ => _.Key == key).Event;

    [Fact] void should_keep_the_command_stream_id_and_subject_for_its_own_event_source() =>
        (ScheduledFor("own").EventStreamId, ScheduledFor("own").Subject).ShouldEqual((_eventStreamId, _subject));

    [Fact] void should_keep_the_command_stream_id_and_subject_when_the_schedule_names_the_command_event_source() =>
        (ScheduledFor("named-own").EventStreamId, ScheduledFor("named-own").Subject).ShouldEqual((_eventStreamId, _subject));

    [Fact] void should_keep_the_command_stream_id_and_subject_when_a_typed_id_names_the_command_event_source() =>
        (ScheduledFor("typed-own").EventStreamId, ScheduledFor("typed-own").Subject).ShouldEqual((_eventStreamId, _subject));

    [Fact] void should_not_give_another_event_source_the_command_stream_id() => ScheduledFor("other").EventStreamId.Value.ShouldEqual(EventStreamId.Default);

    [Fact] void should_not_give_another_event_source_the_command_subject() => ScheduledFor("other").Subject.ShouldBeNull();

    [Fact] void should_keep_the_command_named_tags_for_another_event_source() => ScheduledFor("other").NamedTags.SequenceEqual(_namedTags).ShouldBeTrue();

    [Fact] void should_append_the_event_with_the_command_stream_id_and_subject() =>
        (_events.Single().EventStreamId, _events.Single().Subject).ShouldEqual((_eventStreamId, _subject));

    public record AccountId(string Value) : EventSourceId(Value);
}
