// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Chronicle.Commands;
using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Transactions;

namespace Cratis.Arc.Chronicle.Aggregates;

/// <summary>
/// Represents an implementation of <see cref="IAggregateRootMutation"/>.
/// </summary>
/// <param name="aggregateRootContext">The <see cref="IAggregateRootContext"/> for the aggregate root.</param>
/// <param name="mutator">The <see cref="IAggregateRootMutator"/> for the aggregate root.</param>
/// <param name="eventSequence">The <see cref="IEventSequence"/> for the aggregate root.</param>
public class AggregateRootMutation(
    IAggregateRootContext aggregateRootContext,
    IAggregateRootMutator mutator,
    IEventSequence eventSequence) : IAggregateRootMutation
{
    /// <summary>
    /// The causation aggregate root type property.
    /// </summary>
    public const string AggregateRootCausationTypeProperty = "aggregateRootType";

    /// <summary>
    /// The event sequence id causation property.
    /// </summary>
    public const string CausationEventSequenceIdProperty = "eventSequenceId";

    /// <summary>
    /// The causation type for the aggregate root.
    /// </summary>
    public static readonly CausationType CausationType = "AggregateRoot";

    /// <inheritdoc/>
    public EventSourceId EventSourceId => aggregateRootContext.EventSourceId;

    /// <inheritdoc/>
    public IImmutableList<object> UncommittedEvents { get; private set; } = ImmutableList<object>.Empty;

    /// <inheritdoc/>
    public bool HasEvents => UncommittedEvents.Count > 0;

    /// <inheritdoc/>
    public IAggregateRootMutator Mutator => mutator;

    /// <inheritdoc/>
    public async Task Apply(object @event)
    {
        if ((aggregateRootContext as AggregateRootContext)?.EventTypes?.HasFor(@event.GetType()) == false)
        {
            throw new TypeIsNotAnEventType(@event.GetType());
        }
        var causation = new Causation(DateTimeOffset.Now, CausationType, new Dictionary<string, string>
        {
            { AggregateRootCausationTypeProperty, aggregateRootContext.AggregateRoot.GetType().AssemblyQualifiedName! },
            { CausationEventSequenceIdProperty, eventSequence.Id }
        });

        // An existing undeclared aggregate guards its handled event types across every stream for the id.
        // A new aggregate keeps the any-event-type guard that decided its existence during rehydration.
        // Keep the captured unfiltered tail and the declared-source and legacy-mutator guards unchanged.
        var eventTypes = !aggregateRootContext.HasDeclaredEventSource()
            ? (mutator as IAggregateRootRehydratedScope)?.GuardedEventTypes
            : null;
        var scope = AggregateRootGuardedScope.For(aggregateRootContext);
        var concurrencyScope = new ConcurrencyScope(
            aggregateRootContext.TailEventSequenceNumber,
            EventSourceId,
            scope.EventStreamType,
            scope.EventStreamId,
            scope.EventSourceType,
            eventTypes);

        var freshness = (aggregateRootContext as AggregateRootContext)?.FreshIdentifiers;
        var freshScope = freshness?.Resolve(eventSequence.Id, EventSourceId, null, false);
        concurrencyScope = freshScope ?? concurrencyScope;
        var declared = aggregateRootContext as IAggregateRootEventSourceContext;
        if (aggregateRootContext.UnitOfWOrk.IsEnforcingReadProtection)
        {
            aggregateRootContext.UnitOfWOrk.AddEvents(
                eventSequence.Id,
                [
                    new EventForEventSourceId(EventSourceId, @event, causation)
                    {
                        EventSource = declared?.EventSource,
                        EventStream = declared?.EventStream,
                        EventStreamType = aggregateRootContext.EventStreamType,
                        EventStreamId = aggregateRootContext.EventStreamId,
                        EventSourceType = aggregateRootContext.EventSourceType
                    }
                ],
                [new(EventSourceId, concurrencyScope)],
                freshScope is null ? ConcurrencyScopeOrigin.Aggregate : ConcurrencyScopeOrigin.Explicit);
        }
        else if (declared?.EventSource is null && freshScope is null)
        {
            aggregateRootContext.UnitOfWOrk.AddEvent(
                eventSequence.Id,
                EventSourceId,
                @event,
                causation,
                aggregateRootContext.EventStreamType,
                aggregateRootContext.EventStreamId,
                aggregateRootContext.EventSourceType,
                concurrencyScope);
        }
        else
        {
            // A declared event source is recorded on the event, so it goes in as a self-describing event.
            aggregateRootContext.UnitOfWOrk.AddEvents(
                eventSequence.Id,
                [
                    new EventForEventSourceId(EventSourceId, @event, causation)
                    {
                        EventSource = declared?.EventSource,
                        EventStream = declared?.EventStream,
                        EventStreamType = aggregateRootContext.EventStreamType,
                        EventStreamId = aggregateRootContext.EventStreamId,
                        EventSourceType = aggregateRootContext.EventSourceType
                    }
                ],
                [new(EventSourceId, concurrencyScope)]);
        }

        freshness?.Enrolled(aggregateRootContext.UnitOfWOrk, eventSequence.Id, EventSourceId);
        UncommittedEvents = UncommittedEvents.Add(@event);

        await mutator.Mutate(@event);
    }

    /// <inheritdoc/>
    public async Task<AggregateRootCommitResult> Commit()
    {
        CommandOperationBoundary.ThrowIfActive();
        var events = UncommittedEvents;
        var eventCount = events.Count;
        using var measurementCommit = ReadProtectionMeasurement.Committing();
        var committedByOwner = await TransactionalCommandScope.CommitAggregate(aggregateRootContext.UnitOfWOrk);
        if (!committedByOwner)
        {
            await TransactionalCommandScope.CommitObserved(aggregateRootContext.UnitOfWOrk);
        }

        IEnumerable<EventSequenceNumber> sequenceNumbers = [];
        if (aggregateRootContext.UnitOfWOrk.TryGetLastCommittedEventSequenceNumber(
                out var lastCommittedEventSequenceNumber))
        {
            aggregateRootContext.NextSequenceNumber = lastCommittedEventSequenceNumber + 1;

            // Only derive sequence numbers when this aggregate's events are the whole unit of work. When the unit of
            // work also carries events from elsewhere — for example a second aggregate committed through the same
            // shared unit of work — the tail-minus-count arithmetic would attribute the wrong numbers, so report none
            // rather than fabricate them.
            if (eventCount > 0 && aggregateRootContext.UnitOfWOrk.GetEvents().Count() == eventCount)
            {
                var firstSequenceNumber = lastCommittedEventSequenceNumber.Value - (ulong)(eventCount - 1);
                sequenceNumbers = Enumerable.Range(0, eventCount)
                    .Select(i => (EventSequenceNumber)(firstSequenceNumber + (ulong)i))
                    .ToArray();
            }
        }

        UncommittedEvents = ImmutableList<object>.Empty;

        // Report this aggregate's own events, not the whole unit of work, so Events and SequenceNumbers correspond
        // one-to-one. Violations and errors are legitimately unit-of-work wide and stay sourced from it.
        var result = AggregateRootCommitResult.CreateFrom(aggregateRootContext.UnitOfWOrk, events, sequenceNumbers);

        // A protected read that changed is reported as such, as it is when the command commits at completion.
        var reported = committedByOwner ? TransactionalCommandScope.ReportReadChanges(aggregateRootContext.UnitOfWOrk, result) : result;

        // The kernel's retry outcome of a refused commit is only known to the command's scope, which observed the append.
        return TransactionalCommandScope.ReportCommitRefusal(aggregateRootContext.UnitOfWOrk, reported);
    }
}
