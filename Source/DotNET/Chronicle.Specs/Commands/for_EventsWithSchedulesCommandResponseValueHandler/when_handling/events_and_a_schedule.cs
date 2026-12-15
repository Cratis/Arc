// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class events_and_a_schedule : given.an_events_with_schedules_handler
{
    CommandResult _result;

    async Task Because() => _result = await _handler.Handle(_commandContext, new object[] { new TrialGranted(14), new ScheduledAppend("trial:vessel-1", _due, new TrialExpired("later")) });

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_events_and_the_schedules_in_one_call() => _events.Count().ShouldEqual(1);
    [Fact] void should_append_the_event_to_the_command_event_source() => _events.Single().EventSourceId.ShouldEqual(_eventSourceId);
    [Fact] void should_schedule_one_event() => _schedules.Count().ShouldEqual(1);
    [Fact] void should_use_the_key_and_due_time_of_the_schedule() => (_schedules.Single().Key, _schedules.Single().Due).ShouldEqual(("trial:vessel-1", _due));
    [Fact] void should_schedule_the_event_for_the_command_event_source_by_default() => _schedules.Single().Event.EventSourceId.ShouldEqual(_eventSourceId);
    [Fact] void should_schedule_the_event() => _schedules.Single().Event.Event.ShouldBeOfExactType<TrialExpired>();
}
