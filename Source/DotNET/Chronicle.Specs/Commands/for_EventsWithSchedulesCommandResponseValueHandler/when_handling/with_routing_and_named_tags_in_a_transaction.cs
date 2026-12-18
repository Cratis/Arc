// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.when_handling;

public class with_routing_and_named_tags_in_a_transaction : given.a_definition_routed_events_with_schedules_handler
{
    UnitOfWorkWithNamedTags _unitOfWork;
    EventForEventSourceId _scheduledEvent;

    void Establish()
    {
        _unitOfWork = Substitute.For<UnitOfWorkWithNamedTags>();
        _unitOfWork.When(_ => _.AddScheduledEvents(EventSequenceId.Log, Arg.Any<IEnumerable<ScheduledEvent>>()))
            .Do(call => _scheduledEvent = call.Arg<IEnumerable<ScheduledEvent>>().Single().Event);
    }

    async Task Because()
    {
        CommandTransaction.Current = _unitOfWork;
        await _handler.Handle(_commandContext, new object[] { new TrialGranted(14), new ScheduledAppend("trial", _due, new TrialExpired("later")) });
    }

    void Destroy() => CommandTransaction.Current = null;

    [Fact] void should_schedule_the_event_with_the_command_routing() =>
        (_scheduledEvent.EventSource, _scheduledEvent.EventStream).ShouldEqual((typeof(TrialAccount), EventStreamName));

    [Fact] void should_schedule_the_event_with_the_command_named_tags() => _scheduledEvent.NamedTags.SequenceEqual(_namedTags).ShouldBeTrue();
}
