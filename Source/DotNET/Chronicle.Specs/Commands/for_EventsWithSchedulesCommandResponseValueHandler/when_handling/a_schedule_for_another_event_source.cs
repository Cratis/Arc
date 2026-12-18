// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class a_schedule_for_another_event_source : given.a_definition_routed_events_with_schedules_handler
{
    EventSourceId _other;

    async Task Because()
    {
        _other = EventSourceId.New();
        await _handler.Handle(_commandContext, new object[] { new TrialGranted(14), new ScheduledAppend("trial", _due, new TrialExpired("later"), _other) });
    }

    [Fact] void should_schedule_the_event_for_that_event_source() => _schedules.Single().Event.EventSourceId.ShouldEqual(_other);

    [Fact] void should_schedule_the_event_with_the_command_routing() =>
        _schedules.Select(_ => (_.Event.EventSource, _.Event.EventStream)).Single().ShouldEqual((typeof(TrialAccount), EventStreamName));

    [Fact] void should_schedule_the_event_with_the_command_named_tags() => _schedules.Single().Event.NamedTags.SequenceEqual(_namedTags).ShouldBeTrue();
}
