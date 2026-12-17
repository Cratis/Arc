// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class with_routing_and_named_tags_without_a_transaction : given.an_events_with_schedules_handler
{
    readonly EventSourceType _eventSourceType = "Account";
    readonly EventStreamType _eventStreamType = "Trial";
    readonly EventStreamId _eventStreamId = "vessel-1";
    readonly Subject _subject = "customer";
    readonly NamedTag[] _namedTags = [new("plan", "trial")];
    EventForEventSourceId _immediateEvent;

    void Establish()
    {
        _commandContext.Values[WellKnownCommandContextKeys.EventSourceType] = _eventSourceType;
        _commandContext.Values[WellKnownCommandContextKeys.EventStreamType] = _eventStreamType;
        _commandContext.Values[WellKnownCommandContextKeys.EventStreamId] = _eventStreamId;
        _commandContext.Values[WellKnownCommandContextKeys.Subject] = _subject;
        _commandContext.Values[WellKnownCommandContextKeys.EventTags] = _namedTags;
    }

    async Task Because()
    {
        await _handler.Handle(_commandContext, new object[] { new TrialGranted(14), new ScheduledAppend("trial:vessel-1", _due, new TrialExpired("later")) });
        _immediateEvent = _events.Single();
    }

    [Fact] void should_append_the_immediate_event_with_the_command_routing() =>
        (_immediateEvent.EventSourceType, _immediateEvent.EventStreamType, _immediateEvent.EventStreamId, _immediateEvent.Subject)
        .ShouldEqual((_eventSourceType, _eventStreamType, _eventStreamId, _subject));

    [Fact] void should_append_the_immediate_event_with_the_command_named_tags() => _immediateEvent.NamedTags.SequenceEqual(_namedTags).ShouldBeTrue();
}
