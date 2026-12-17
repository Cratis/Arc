// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Commands.for_EventsWithSchedulesCommandResponseValueHandler.given;

public class an_events_with_schedules_handler : Specification
{
    protected static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    protected EventsWithSchedulesCommandResponseValueHandler _handler;
    protected IEventLog _eventLog;
    protected IEventTypes _eventTypes;
    protected CommandContext _commandContext;
    protected CorrelationId _correlationId;
    protected EventSourceId _eventSourceId;
    protected RecordedAppend _recordedAppend;
    protected IEnumerable<EventForEventSourceId> _events => _recordedAppend.Events;
    protected IEnumerable<ScheduledEvent> _schedules => _recordedAppend.Schedules;
    protected AppendManyResult _appendResult;

    void Establish()
    {
        _recordedAppend = new();
        var inner = Substitute.For<IEventLog>();
        inner.Id.Returns(EventSequenceId.Log);
        _eventLog = SchedulingEventLog.Create(inner, _recordedAppend);
        _eventTypes = Substitute.For<IEventTypes>();
        _eventTypes.HasFor(Arg.Any<Type>()).Returns(call => call.Arg<Type>() == typeof(TrialGranted) || call.Arg<Type>() == typeof(TrialExpired));
        var strategies = Substitute.For<IConcurrencyScopeStrategies>();
        var strategy = Substitute.For<IConcurrencyScopeStrategy>();
        strategies.GetFor(Arg.Any<IEventSequence>()).Returns(strategy);
        strategy.StandInForAnOptimisticStrategy();
        _handler = new EventsWithSchedulesCommandResponseValueHandler(_eventLog, _eventTypes, strategies);

        _correlationId = Guid.NewGuid();
        _eventSourceId = EventSourceId.New();
        var command = new TestCommand { EventSourceId = _eventSourceId };
        _commandContext = new CommandContext(_correlationId, typeof(TestCommand), command, [], new CommandContextValues { { WellKnownCommandContextKeys.EventSourceId, _eventSourceId } }, null);

        _appendResult = AppendManyResult.Success(_correlationId, []);
        _recordedAppend.Result = () => _appendResult;
    }

    public class TestCommand
    {
        public EventSourceId EventSourceId { get; set; } = EventSourceId.Unspecified;
    }

    [EventType("Arc.Chronicle.Specs.Schedules.TrialGranted")]
    public record TrialGranted(int Days);

    [EventType("Arc.Chronicle.Specs.Schedules.TrialExpired")]
    public record TrialExpired(string EndsAt);
}
