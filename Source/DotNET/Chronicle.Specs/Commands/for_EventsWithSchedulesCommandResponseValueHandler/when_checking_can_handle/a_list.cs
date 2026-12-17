// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_checking_can_handle;

public class a_list : given.an_events_with_schedules_handler
{
    bool _withSchedule;
    bool _withoutSchedule;
    bool _withSomethingElse;

    void Because()
    {
        _withSchedule = _handler.CanHandle(_commandContext, new object[] { new TrialGranted(1), new ScheduledAppend("k", _due, new TrialExpired("x")) });
        _withoutSchedule = _handler.CanHandle(_commandContext, new object[] { new TrialGranted(1) });
        _withSomethingElse = _handler.CanHandle(_commandContext, new object[] { new ScheduledAppend("k", _due, new TrialExpired("x")), "not an event" });
    }

    [Fact] void should_handle_a_list_with_a_schedule() => _withSchedule.ShouldBeTrue();
    [Fact] void should_leave_a_list_without_one_to_the_events_handler() => _withoutSchedule.ShouldBeFalse();
    [Fact] void should_not_handle_a_list_with_something_that_is_not_an_event() => _withSomethingElse.ShouldBeFalse();
}
