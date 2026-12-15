// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class a_schedule_without_events : given.an_events_with_schedules_handler
{
    CommandResult _result;

    async Task Because() => _result = await _handler.Handle(_commandContext, new object[] { new ScheduledAppend("trial", _due, new TrialExpired("later")) });

    [Fact] void should_not_be_successful() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_append_nothing() => _recordedAppend.Calls.ShouldEqual(0);
}
