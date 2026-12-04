// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reactive.Linq;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Transactions;
using Cratis.Execution;
using Cratis.Monads;

namespace Cratis.Arc.Chronicle.Testing.Commands;

/// <summary>
/// Wraps the in-memory event log for command scenarios and their read model observations.
/// <see cref="Transactional"/> is built over the harness's real
/// <see cref="IUnitOfWorkManager"/> — the in-memory log itself carries a manager that does not support units of
/// work, which would make the explicit transactional style throw in tests while it works in production.
/// </summary>
/// <param name="inner">The in-memory <see cref="IEventLog"/> to delegate to.</param>
/// <param name="unitOfWorkManager">The harness's real <see cref="IUnitOfWorkManager"/>.</param>
/// <param name="isolateAppendNotifications">Whether to deliver append notifications without the publisher's context.</param>
internal sealed class EventLogForScenario(IEventLog inner, IUnitOfWorkManager unitOfWorkManager, bool isolateAppendNotifications = false) : IEventLog
{
    /// <summary>
    /// Gets the successful completions recorded by this log.
    /// </summary>
    public List<(EventStreamType EventStreamType, EventStreamId EventStreamId)> CompletedStreams { get; } = [];

    /// <summary>
    /// Gets the successful scoped completions recorded by this log.
    /// </summary>
    public List<ClosedStreamScope> CompletedStreamScopes { get; } = [];

    /// <inheritdoc/>
    public EventSequenceId Id => inner.Id;

    /// <inheritdoc/>
    public IObservable<IEnumerable<AppendedEventWithResult>> AppendOperations => isolateAppendNotifications
        ? OutsidePublisherContext(inner.AppendOperations)
        : inner.AppendOperations;

    /// <inheritdoc/>
    public ITransactionalEventSequence Transactional => new TransactionalEventSequence(inner, unitOfWorkManager);

    /// <inheritdoc/>
    public Task<AppendResult> Append(EventSourceId eventSourceId, object @event, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, EventSourceType? eventSourceType = null, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, ConcurrencyScope? concurrencyScope = null, DateTimeOffset? occurred = null, Subject? subject = null) =>
        inner.Append(eventSourceId, @event, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendMany(EventSourceId eventSourceId, IEnumerable<object> events, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, EventSourceType? eventSourceType = null, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, ConcurrencyScope? concurrencyScope = null, DateTimeOffset? occurred = null, Subject? subject = null) =>
        inner.AppendMany(eventSourceId, events, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendMany(IEnumerable<EventForEventSourceId> events, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = null) =>
        inner.AppendMany(events, correlationId, tags, concurrencyScopes);

    /// <inheritdoc/>
    public Task<AppendResult> AppendWithNamedTags(EventSourceId eventSourceId, object @event, IEnumerable<NamedTag> namedTags, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, EventSourceType? eventSourceType = null, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, ConcurrencyScope? concurrencyScope = null, DateTimeOffset? occurred = null, Subject? subject = null) =>
        inner.AppendWithNamedTags(eventSourceId, @event, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithNamedTags(EventSourceId eventSourceId, IEnumerable<object> events, IEnumerable<NamedTag> namedTags, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, EventSourceType? eventSourceType = null, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, ConcurrencyScope? concurrencyScope = null, DateTimeOffset? occurred = null, Subject? subject = null) =>
        inner.AppendManyWithNamedTags(eventSourceId, events, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithNamedTags(IEnumerable<EventForEventSourceId> events, IEnumerable<NamedTag> namedTags, CorrelationId? correlationId = null, IEnumerable<string>? tags = null, IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = null) =>
        inner.AppendManyWithNamedTags(events, namedTags, correlationId, tags, concurrencyScopes);

    /// <inheritdoc/>
    public Task<IImmutableList<AppendedEvent>> GetForEventSourceIdAndEventTypes(EventSourceId eventSourceId, IEnumerable<EventType> filterEventTypes, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, EventSourceType? eventSourceType = null) =>
        inner.GetForEventSourceIdAndEventTypes(eventSourceId, filterEventTypes, eventStreamType, eventStreamId, eventSourceType);

    /// <inheritdoc/>
    public Task<bool> HasEventsFor(EventSourceId eventSourceId) => inner.HasEventsFor(eventSourceId);

    /// <inheritdoc/>
    public Task<IImmutableList<AppendedEvent>> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = null, IEnumerable<EventType>? filterEventTypes = null) =>
        inner.GetFromSequenceNumber(sequenceNumber, eventSourceId, filterEventTypes);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetNextSequenceNumber() => inner.GetNextSequenceNumber();

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumber(EventSourceId? eventSourceId = null, EventSourceType? eventSourceType = null, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null, IEnumerable<EventType>? filterEventTypes = null) =>
        inner.GetTailSequenceNumber(eventSourceId, eventSourceType, eventStreamType, eventStreamId, filterEventTypes);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumberForObserver(Type type) => inner.GetTailSequenceNumberForObserver(type);

    /// <inheritdoc/>
    public Task Revise(EventSequenceNumber sequenceNumber, object @event) => inner.Revise(sequenceNumber, @event);

    /// <inheritdoc/>
    public Task Redact(EventSequenceNumber sequenceNumber, RedactionReason reason) => inner.Redact(sequenceNumber, reason);

    /// <inheritdoc/>
    public Task Redact(EventSourceId eventSourceId, RedactionReason reason, params Type[] clrEventTypes) => inner.Redact(eventSourceId, reason, clrEventTypes);

    /// <inheritdoc/>
    public Task<bool> IsStreamCompleted(ClosedStreamScope scope) => inner.IsStreamCompleted(scope);

    /// <inheritdoc/>
    public Task<bool> IsStreamCompleted(EventStreamType eventStreamType, EventStreamId eventStreamId) => inner.IsStreamCompleted(eventStreamType, eventStreamId);

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(ClosedStreamScope scope, EventSequenceNumber? expectedTailSequenceNumber = default)
    {
        var result = await inner.CompleteStream(scope, expectedTailSequenceNumber);
        if (IsCompleted(result))
        {
            CompletedStreamScopes.Add(scope);
            if (scope.EventStreamType is { } streamType && scope.EventStreamId is { } streamId)
            {
                CompletedStreams.Add((streamType, streamId));
            }
        }

        return result;
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(EventStreamType eventStreamType, EventStreamId eventStreamId)
    {
        var result = await inner.CompleteStream(eventStreamType, eventStreamId);
        if (IsCompleted(result))
        {
            CompletedStreams.Add((eventStreamType, eventStreamId));
        }

        return result;
    }

    static IObservable<T> OutsidePublisherContext<T>(IObservable<T> appends) =>
        Observable.Create<T>(observer =>
        {
            // Refold inline, before the next append can change the log, but outside the command's context.
            var context = CaptureSubscriberContext();
            return appends.Materialize().Subscribe(notification =>
                ExecutionContext.Run(context, _ => notification.Accept(observer), null));
        });

    static ExecutionContext CaptureSubscriberContext()
    {
        if (ExecutionContext.Capture() is { } context)
        {
            return context;
        }

        // Capture skips suppressed contexts. Restore flow only long enough to take the inline snapshot.
        ExecutionContext.RestoreFlow();
        try
        {
            return ExecutionContext.Capture()!;
        }
        finally
        {
            ExecutionContext.SuppressFlow();
        }
    }

    static bool IsCompleted(Result<EventSequenceNumber, CompleteStreamError> result) =>
        result.IsSuccess || (result.TryGetError(out var error) && error == CompleteStreamError.AlreadyCompleted);
}
