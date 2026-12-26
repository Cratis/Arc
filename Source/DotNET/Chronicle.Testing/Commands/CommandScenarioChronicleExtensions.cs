// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using Cratis.Arc.Chronicle.Streams;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Testing.EventSequences;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Testing.Commands;

/// <summary>
/// Provides Chronicle-specific extension properties for <see cref="CommandScenario{TCommand}"/>.
/// </summary>
/// <remarks>
/// These extension properties are available on any <see cref="CommandScenario{TCommand}"/> instance
/// when the <c>Cratis.Arc.Chronicle.Testing</c> package is referenced and
/// <see cref="ChronicleCommandScenarioExtender"/> has populated the scenario context.
/// </remarks>
public static class CommandScenarioChronicleExtensions
{
    extension<TCommand>(CommandScenario<TCommand> scenario)
    {
        /// <summary>
        /// Gets the <see cref="EventScenario"/> that provides the in-memory event log and
        /// a fluent builder for seeding pre-existing events.
        /// </summary>
        /// <remarks>
        /// Use <see cref="EventScenario.Given"/> to seed events before the command runs in legacy mode.
        /// </remarks>
        /// <exception cref="EventScenarioUnavailableInDecisionMode">The decision-mode store cannot be represented as an EventScenario.</exception>
        public EventScenario EventScenario =>
            scenario.Context.ContainsKey(ChronicleCommandScenarioExtender.DecisionScenarioKey)
                ? throw new EventScenarioUnavailableInDecisionMode()
                : (EventScenario)scenario.Context[ChronicleCommandScenarioExtender.ContextKey];

        /// <summary>
        /// Gets the <see cref="IEventLog"/> from the in-process Chronicle event scenario.
        /// </summary>
        public IEventLog EventLog =>
            scenario.Context.TryGetValue(ChronicleCommandScenarioExtender.DecisionScenarioKey, out var decision)
                ? ((DecisionCommandScenario)decision).EventLog
                : ((EventScenario)scenario.Context[ChronicleCommandScenarioExtender.ContextKey]).EventLog;

        /// <summary>
        /// Gets the <see cref="IEventSequence"/> from the in-process Chronicle event scenario.
        /// </summary>
        public IEventSequence EventSequence =>
            scenario.Context.TryGetValue(ChronicleCommandScenarioExtender.DecisionScenarioKey, out var decision)
                ? ((DecisionCommandScenario)decision).EventSequence
                : ((EventScenario)scenario.Context[ChronicleCommandScenarioExtender.ContextKey]).EventSequence;

        /// <summary>
        /// Gets the events appended to the event log during command execution, captured via the
        /// <c>AppendOperations</c> observable on the client-side event log.
        /// </summary>
        /// <remarks>
        /// Use the assertion helpers in <see cref="CommandScenarioChronicleAssertionExtensions"/>
        /// to assert on these captured events.
        /// </remarks>
        public IReadOnlyList<AppendedEventWithResult> AppendedEvents =>
            (List<AppendedEventWithResult>)scenario.Context[ChronicleCommandScenarioExtender.AppendedEventsKey];

        /// <summary>
        /// Gets successful stream completions recorded by the scenario event log, including idempotent completions.
        /// </summary>
        public IReadOnlyList<(EventStreamType EventStreamType, EventStreamId EventStreamId)> CompletedStreams =>
            scenario.Services.LastOrDefault(_ => _.ServiceType == typeof(IEventLog))?.ImplementationInstance is EventLogForScenario eventLog
                ? eventLog.CompletedStreams.AsReadOnly()
                : [];

        /// <summary>
        /// Gets the Chronicle-specific given builder for setting up command scenario state.
        /// </summary>
        public CommandScenarioChronicleGivenBuilder<TCommand> Given =>
            new(scenario);

        /// <summary>
        /// Enables the shared decision log explicitly for scenarios whose command declarations cannot be selected at construction.
        /// </summary>
        /// <remarks>
        /// Use this for an untyped <c>CommandScenario&lt;object&gt;</c> before seeding events or read models and before
        /// the first Execute or Validate call. Typed scenarios select decision reads automatically from their command declarations.
        /// </remarks>
        /// <returns>The scenario for further configuration.</returns>
        /// <exception cref="DecisionReadsMustBeEnabledBeforeExecution">The scenario has already initialized.</exception>
        /// <exception cref="DecisionReadsMustBeEnabledBeforeSeeding">Legacy state has been seeded.</exception>
        /// <exception cref="DecisionScenarioCannotOrderCustomExecutionScopes">Custom execution scopes cannot be safely ordered around the owner.</exception>
        public CommandScenario<TCommand> EnableDecisionReads()
        {
            if (scenario.IsInitialized)
            {
                throw new DecisionReadsMustBeEnabledBeforeExecution();
            }

            ChronicleCommandScenarioExtender.EnableDecisionReads(scenario.Services, scenario.Context);
            return scenario;
        }

        /// <summary>
        /// Resolves a route from the scenario's discovered event source definitions before seeding.
        /// </summary>
        public IEventRoutes EventRoutes
        {
            get
            {
                using var services = scenario.Services.BuildServiceProvider();

                return new EventRoutes(services.GetRequiredService<IEventSources>());
            }
        }

        /// <summary>
        /// Queues routed competing facts after the handler reads and before its owner commits, with or without decision mode.
        /// Verifies the framework's concurrency handling; not part of recommended application testing. Use only for a specific, explicit need.
        /// </summary>
        /// <param name="eventSourceId">The source changed by the competitor.</param>
        /// <param name="route">The competitor's route.</param>
        /// <param name="events">The competing facts.</param>
        /// <exception cref="CompetingEventsMustBeQueuedBeforeExecution">The scenario cannot configure competing appends after initialization or during execution.</exception>
        /// <exception cref="ConcurrentAppendsCannotOrderCustomExecutionScopes">Custom execution scopes cannot be safely ordered around the owner.</exception>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void AppendConcurrently(EventSourceId eventSourceId, EventRoute route, params object[] events) =>
            CompetingScenario(scenario).QueueCompetingAppend(eventSourceId, events, route);

        /// <summary>
        /// Queues competing facts to append after the handler reads and before its owner commits, with or without decision mode.
        /// Verifies the framework's concurrency handling; not part of recommended application testing. Use only for a specific, explicit need.
        /// </summary>
        /// <param name="eventSourceId">The source being changed by a competitor.</param>
        /// <param name="events">The competing events.</param>
        /// <exception cref="CompetingEventsMustBeQueuedBeforeExecution">The scenario cannot configure competing appends after initialization or during execution.</exception>
        /// <exception cref="ConcurrentAppendsCannotOrderCustomExecutionScopes">Custom execution scopes cannot be safely ordered around the owner.</exception>
        [EditorBrowsable(EditorBrowsableState.Never)]
        public void AppendConcurrently(EventSourceId eventSourceId, params object[] events) =>
            CompetingScenario(scenario).QueueCompetingAppend(eventSourceId, events);
    }

    static DecisionCommandScenario CompetingScenario<TCommand>(CommandScenario<TCommand> scenario)
    {
        if (scenario.Context.TryGetValue(ChronicleCommandScenarioExtender.DecisionScenarioKey, out var decision))
        {
            return (DecisionCommandScenario)decision;
        }
        if (scenario.Context.TryGetValue(ChronicleCommandScenarioExtender.ConcurrentScenarioKey, out var concurrent))
        {
            return (DecisionCommandScenario)concurrent;
        }
        if (scenario.IsInitialized)
        {
            throw new CompetingEventsMustBeQueuedBeforeExecution();
        }

        return ChronicleCommandScenarioExtender.EnableConcurrentAppends(scenario.Services, scenario.Context);
    }
}
