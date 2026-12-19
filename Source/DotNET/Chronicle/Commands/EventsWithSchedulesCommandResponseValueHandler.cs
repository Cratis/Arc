// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Handles a command's returned list of events that also holds <see cref="ScheduledAppend"/>s: the events are appended now and
/// the scheduled events later, committed together in one transaction.
/// </summary>
/// <param name="eventLog">The <see cref="IEventLog"/> the events are appended to.</param>
/// <param name="eventTypes">The <see cref="IEventTypes"/> that tell an event from anything else.</param>
/// <param name="concurrencyScopeStrategies">The <see cref="IConcurrencyScopeStrategies"/> that decide the concurrency scope.</param>
public class EventsWithSchedulesCommandResponseValueHandler(
    IEventLog eventLog,
    IEventTypes eventTypes,
    IConcurrencyScopeStrategies concurrencyScopeStrategies) : ICommandResponseValueHandler
{
    /// <inheritdoc/>
    public bool CanHandle(CommandContext commandContext, object value) =>
        value is IEnumerable<object> items &&
        commandContext.HasEventSourceId() &&
        items.Any(item => item is ScheduledAppend) &&
        items.All(item => item is ScheduledAppend || (item is not null && eventTypes.HasFor(item.GetType())));

    /// <inheritdoc/>
    public async Task<CommandResult> Handle(CommandContext commandContext, object value)
    {
        var items = ((IEnumerable<object>)value).ToArray();
        var events = items.Where(item => item is not ScheduledAppend).ToArray();
        var schedules = items.OfType<ScheduledAppend>().ToArray();
        if (events.Length == 0)
        {
            // A schedule commits with events; with none there is nothing to commit it with, and a lone schedule would be a silent
            // no-op in a command whose result says it recorded something.
            return CommandResult.Error(commandContext.CorrelationId, "A command that schedules an event must also append one; use ScheduleAppend on the event log to schedule alone.");
        }

        var eventSourceId = commandContext.GetEventSourceId();
        var concurrencyScope = await ConcurrencyScopeBuilder.BuildFor(commandContext, concurrencyScopeStrategies.GetFor(eventLog), eventSourceId);
        concurrencyScope = FreshIdentifierScopes.For(commandContext).Resolve(eventLog.Id, eventSourceId, concurrencyScope, false);
        var routing = CommandTransactionAppender.ResolveRouting(null, commandContext);
        if (!CommandTransaction.TryGetActive(out var unitOfWork))
        {
            CommandTransaction.RefuseImmediateAppend();
        }

        var namedTags = commandContext.ResolveEventTags().ToArray();
        var scheduled = schedules
            .Select(schedule => new ScheduledEvent(
                schedule.Key,
                schedule.Due,
                CommandTransactionAppender.CreateRoutedEvent(
                    schedule.EventSourceId ?? eventSourceId,
                    schedule.Event,
                    RoutingFor(schedule, eventSourceId, routing),
                    namedTags,
                    causation: eventLog.CreateCommandCausation(commandContext))))
            .ToArray();

        if (unitOfWork is not null)
        {
            foreach (var @event in events)
            {
                eventLog.TryEnrollForCommand(eventSourceId, @event, commandContext, concurrencyScope, routing: routing, resolvedNamedTags: namedTags);
            }

            unitOfWork.AddScheduledEvents(eventLog.Id, scheduled);
            return CommandResult.Success(commandContext.CorrelationId);
        }

        var result = await eventLog.AppendManyWithSchedules(
            events.Select(@event => CommandTransactionAppender.CreateRoutedEvent(eventSourceId, @event, routing, namedTags, causation: eventLog.CreateCommandCausation(commandContext))),
            scheduled,
            concurrencyScopes: concurrencyScope is null ? null : [new(eventSourceId, concurrencyScope)]);

        return result.IsSuccess ? CommandResult.Success(commandContext.CorrelationId) : result.ToCommandResult(commandContext, eventLog.Id);
    }

    /// <summary>
    /// Gets the routing for a scheduled event. The command's stream id and subject describe the command's own event source, so a
    /// schedule for another event source keeps the command's definition, stream name and tags but takes neither of them. Ids are
    /// compared by value, so a typed id for the command's own event source counts as the same source.
    /// </summary>
    /// <param name="schedule">The <see cref="ScheduledAppend"/>.</param>
    /// <param name="eventSourceId">The command's <see cref="EventSourceId"/>.</param>
    /// <param name="routing">The command's <see cref="EventRouting"/>.</param>
    /// <returns>The <see cref="EventRouting"/> for the scheduled event.</returns>
    static EventRouting RoutingFor(ScheduledAppend schedule, EventSourceId eventSourceId, EventRouting routing) =>
        schedule.EventSourceId is { } target && target.Value != eventSourceId.Value
            ? routing with { EventStreamId = null, Subject = null }
            : routing;
}
