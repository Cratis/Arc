// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Arc.Commands;
using Cratis.Chronicle;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Transactions;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Enrolls events a command returns from its handler into the command's transaction, so they commit atomically with
/// the command and roll back when it fails. When no command transaction is active the caller falls through to its
/// immediate append.
/// </summary>
internal static class CommandTransactionAppender
{
    /// <summary>
    /// The causation property carrying the event sequence id.
    /// </summary>
    internal const string CausationEventSequenceIdProperty = CommandCausation.EventSequenceIdProperty;

    /// <summary>
    /// The causation type recorded for events a command appends through its transaction.
    /// </summary>
    internal static readonly CausationType CausationType = CommandCausation.Type;

    /// <summary>
    /// Creates the causation recorded for an event returned from a command handler.
    /// </summary>
    /// <param name="eventLog">The <see cref="IEventLog"/> the event targets.</param>
    /// <param name="commandContext">The <see cref="CommandContext"/> of the command that produced the event.</param>
    /// <returns>The command causation for the event.</returns>
    /// <remarks>
    /// The causation names the command, not just the fact that a command was involved. An event whose causation
    /// says only "Command" can be traced back to the pipeline and no further, which is no more than the event
    /// already implies.
    /// </remarks>
    internal static Causation CreateCommandCausation(this IEventLog eventLog, CommandContext commandContext)
    {
        var properties = CommandCausation.PropertiesFor(commandContext.Type, commandContext.Command);
        properties[CausationEventSequenceIdProperty] = eventLog.Id;
        return new(DateTimeOffset.Now, CausationType, properties);
    }

    /// <summary>
    /// Applies the command context metadata used by returned-event handlers to an event for an explicit event source.
    /// </summary>
    /// <param name="eventLog">The <see cref="IEventLog"/> the event targets.</param>
    /// <param name="event">The event and target event source returned by the command.</param>
    /// <param name="commandContext">The <see cref="CommandContext"/> carrying the event metadata.</param>
    /// <param name="eventSources">The registered event source definitions.</param>
    /// <returns>A new event value carrying the command metadata.</returns>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">A legacy wrapper route names a known definition and an undeclared stream on a definition-routed command.</exception>
    /// <remarks>
    /// A routing value set on the wrapper (<see cref="EventForEventSourceId.EventSourceType"/>,
    /// <see cref="EventForEventSourceId.EventStreamType"/>, <see cref="EventForEventSourceId.EventStreamId"/>,
    /// <see cref="EventForEventSourceId.Subject"/>) wins over the command context. A value is set when it differs
    /// from its sentinel (<c>Default</c>, <c>All</c>, <c>Default</c>, and not null); otherwise the command context
    /// value is used.
    /// <para>
    /// The wrapper's own <see cref="EventForEventSourceId.Occurred"/> and <see cref="EventForEventSourceId.Tags"/> are
    /// kept: they are values the command supplied for this particular event, and dropping them would silently record
    /// the append time and no tags instead.
    /// </para>
    /// </remarks>
    internal static EventForEventSourceId WithCommandMetadata(this IEventLog eventLog, EventForEventSourceId @event, CommandContext commandContext, IEventSources eventSources) =>
        WithRouting(eventLog, @event, commandContext, ResolveRouting(@event, commandContext, eventSources));

    /// <summary>
    /// Resolves the routing for an event: a value set on the wrapper wins, otherwise the command context value is used.
    /// </summary>
    /// <param name="event">The wrapper the command returned, or null for a plain event that has no routing of its own.</param>
    /// <param name="commandContext">The <see cref="CommandContext"/> carrying the fallback event metadata.</param>
    /// <param name="eventSources">The registered definitions, required by handlers resolving wrapper routes.</param>
    /// <returns>The resolved <see cref="EventRouting"/>.</returns>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">A legacy wrapper route names a known definition and an undeclared stream on a definition-routed command.</exception>
    /// <exception cref="IdempotentAppendsNotSupported">The wrapper carries an <see cref="EventForEventSourceId.IdempotencyKey"/>, which the command path cannot honor.</exception>
    /// <remarks>
    /// A keyed wrapper is refused rather than appended without its key, which would silently turn a repeat command
    /// into a duplicate event. Keyed appends are supported through <see cref="Occurrences.IOccurrenceCommandExecutor"/>.
    /// </remarks>
    internal static EventRouting ResolveRouting(EventForEventSourceId? @event, CommandContext commandContext, IEventSources? eventSources = default)
    {
        if (@event?.IdempotencyKey is not null)
        {
            throw new IdempotentAppendsNotSupported("on an event a command returns; use IOccurrenceCommandExecutor for keyed events");
        }

        var (eventSource, eventStream) = ResolveDefinition(@event, commandContext, eventSources);

        return new(
            @event is not null && @event.EventStreamType != EventStreamType.All ? @event.EventStreamType : commandContext.GetEventStreamType(),
            @event is not null && @event.EventStreamId != EventStreamId.Default ? @event.EventStreamId : commandContext.GetEventStreamId(),
            @event is not null && @event.EventSourceType != EventSourceType.Default ? @event.EventSourceType : commandContext.GetEventSourceType(),
            @event?.Subject ?? commandContext.GetSubject(),
            eventSource,
            eventStream);
    }

    /// <summary>
    /// Resolves the event source definition and stream an event is appended through.
    /// </summary>
    /// <param name="event">The wrapper the command returned, or null for a plain event.</param>
    /// <param name="commandContext">The <see cref="CommandContext"/> carrying the fallback definition.</param>
    /// <param name="eventSources">The registered definitions, required by handlers resolving wrapper routes.</param>
    /// <returns>The definition type and stream name; the definition is null when the event is appended by string routing.</returns>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">A legacy wrapper route names a known definition and an undeclared stream on a definition-routed command.</exception>
    /// <remarks>
    /// The definition and its stream are one routing decision, so the wrapper replaces them together. A wrapper naming
    /// another definition brings its own stream and inherits none of the command's. A wrapper that only names a stream
    /// uses the command's definition. A wrapper that routes with the legacy source or stream type strings leaves the
    /// definition out entirely: appending through the command's definition would silently discard those strings.
    /// </remarks>
    internal static (Type? EventSource, string? EventStream) ResolveDefinition(EventForEventSourceId? @event, CommandContext commandContext, IEventSources? eventSources = default)
    {
        if (@event?.EventSource is not null)
        {
            return (@event.EventSource, @event.EventStream);
        }

        if (@event is not null && (@event.EventSourceType != EventSourceType.Default || @event.EventStreamType != EventStreamType.All))
        {
            ValidateLegacyRouting(@event, commandContext, eventSources);
            return (null, null);
        }

        return (commandContext.GetEventSource(), @event?.EventStream ?? commandContext.GetEventStream());
    }

    /// <summary>
    /// Gets the tags the command supplied on an event wrapper, or null when it supplied none.
    /// </summary>
    /// <param name="event">The event and target event source returned by the command.</param>
    /// <returns>The supplied tags, or null when the wrapper carries none.</returns>
    /// <remarks>
    /// A wrapper's tags default to an empty collection. Chronicle treats empty and null alike, so an untagged
    /// wrapper appends exactly as it did before wrapper tags were forwarded.
    /// </remarks>
    internal static IEnumerable<string>? SuppliedTags(this EventForEventSourceId @event) =>
        @event.Tags is { } tags && tags.Any() ? tags : null;

    /// <summary>
    /// Merges wrapper tags followed by command tags, distinct by name and value.
    /// </summary>
    /// <param name="commandContext">The command context.</param>
    /// <param name="namedTags">The wrapper's named tags, if any.</param>
    /// <returns>The merged tag snapshot.</returns>
    internal static NamedTag[] MergeEventTags(CommandContext commandContext, IEnumerable<NamedTag>? namedTags = default) =>
        (namedTags ?? []).Concat(commandContext.ResolveEventTags()).DistinctBy(_ => (_.Name.Value, _.Value)).ToArray();

    /// <summary>
    /// Tries to enroll the event in the command's transaction, using the same metadata the immediate append would
    /// use from the <see cref="CommandContext"/>.
    /// </summary>
    /// <param name="eventLog">The <see cref="IEventLog"/> the event targets.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> to append for.</param>
    /// <param name="event">The event to enroll.</param>
    /// <param name="commandContext">The <see cref="CommandContext"/> carrying the event metadata.</param>
    /// <param name="concurrencyScope">The optional <see cref="ConcurrencyScope"/> for the append.</param>
    /// <param name="tags">Optional tags the command supplied for this event.</param>
    /// <param name="occurred">Optional occurrence time the command supplied for this event.</param>
    /// <param name="routing">Optional resolved routing; defaults to the command context.</param>
    /// <param name="namedTags">Optional named tags supplied on the event wrapper.</param>
    /// <param name="resolvedNamedTags">Optional final tag snapshot, including any wrapper and command tags. When supplied, tags are not resolved again.</param>
    /// <returns>True when the event was enrolled in the command's transaction; false when no transaction is active.</returns>
    internal static bool TryEnrollForCommand(
        this IEventLog eventLog,
        EventSourceId eventSourceId,
        object @event,
        CommandContext commandContext,
        ConcurrencyScope? concurrencyScope,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        EventRouting? routing = default,
        IEnumerable<NamedTag>? namedTags = default,
        NamedTag[]? resolvedNamedTags = default)
    {
        routing ??= ResolveRouting(null, commandContext);
        var freshness = FreshIdentifierScopes.For(commandContext);
        concurrencyScope = freshness.Resolve(eventLog.Id, eventSourceId, concurrencyScope, false);
        var mergedTags = resolvedNamedTags ?? MergeEventTags(commandContext, namedTags);
        if (!CommandTransaction.TryGetActive(out var unitOfWork))
        {
            CommandTransaction.RefuseImmediateAppend();
            return false;
        }

        if (concurrencyScope is not null) ReadProtectionMeasurement.Current?.Scope(eventSourceId, concurrencyScope, "Explicit scope");
        if (unitOfWork.IsEnforcingReadProtection)
        {
            var declared = ConcurrencyScopeBuilder.DeclaredFor(commandContext);
            var origin = concurrencyScope is null ? ConcurrencyScopeOrigin.Routing : ConcurrencyScopeOrigin.Explicit;
            if (routing.EventSource is not null)
            {
                var wrapper = new EventForEventSourceId(eventSourceId, @event, eventLog.CreateCommandCausation(commandContext))
                {
                    EventSource = routing.EventSource,
                    EventStream = routing.EventStream,
                    EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
                    DeclaredConcurrency = declared,
                    Subject = routing.Subject,
                    Occurred = occurred,
                    Tags = tags ?? [],
                    NamedTags = mergedTags
                };
                unitOfWork.AddEvents(eventLog.Id, [wrapper], [new(eventSourceId, concurrencyScope ?? ConcurrencyScope.NotSet)], origin);
            }
            else
            {
                unitOfWork.AddEventWithOptions(eventLog.Id, eventSourceId, @event, eventLog.CreateCommandCausation(commandContext), new(
                    routing.EventStreamType,
                    routing.EventStreamId,
                    routing.EventSourceType,
                    concurrencyScope,
                    origin,
                    tags,
                    mergedTags,
                    occurred,
                    routing.Subject)
                {
                    DeclaredConcurrency = declared
                });
            }
        }
        else if (routing.EventSource is not null || freshness.HasGuard(eventLog.Id, eventSourceId))
        {
            var eventForEventSource = new EventForEventSourceId(eventSourceId, @event, eventLog.CreateCommandCausation(commandContext))
            {
                EventSource = routing.EventSource,
                EventStream = routing.EventStream,
                EventSourceType = routing.EventSource is null ? routing.EventSourceType ?? EventSourceType.Default : EventSourceType.Default,
                EventStreamType = routing.EventSource is null ? routing.EventStreamType ?? EventStreamType.All : EventStreamType.All,
                EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
                Subject = routing.Subject,
                Occurred = occurred,
                Tags = tags ?? [],
                NamedTags = mergedTags
            };
            unitOfWork.AddEvents(
                eventLog.Id,
                [eventForEventSource],
                [new(eventSourceId, concurrencyScope ?? ConcurrencyScope.NotSet)]);
        }
        else if (mergedTags.Length > 0)
        {
            unitOfWork.AddEventWithNamedTags(
                eventLog.Id,
                eventSourceId,
                @event,
                mergedTags,
                eventLog.CreateCommandCausation(commandContext),
                routing.EventStreamType,
                routing.EventStreamId,
                routing.EventSourceType,
                concurrencyScope,
                tags,
                occurred,
                routing.Subject);
        }
        else
        {
            unitOfWork.AddEvent(
                eventLog.Id,
                eventSourceId,
                @event,
                eventLog.CreateCommandCausation(commandContext),
                routing.EventStreamType,
                routing.EventStreamId,
                routing.EventSourceType,
                concurrencyScope,
                tags,
                occurred,
                routing.Subject);
        }

        freshness.Enrolled(unitOfWork, eventLog.Id, eventSourceId);

        return true;
    }

    /// <summary>
    /// Appends an event using definition routing when a command declares it, otherwise using legacy routing.
    /// </summary>
    /// <param name="eventLog">The event log to append to.</param>
    /// <param name="eventSourceId">The event source instance id.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="routing">The resolved routing metadata.</param>
    /// <param name="concurrencyScope">The optional concurrency scope.</param>
    /// <param name="tags">The optional tags.</param>
    /// <param name="occurred">The optional occurrence time.</param>
    /// <param name="namedTags">The merged named tags.</param>
    /// <returns>The append result.</returns>
    internal static async Task<IAppendResult> AppendForCommand(
        this IEventLog eventLog,
        EventSourceId eventSourceId,
        object @event,
        EventRouting routing,
        ConcurrencyScope? concurrencyScope,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        IEnumerable<NamedTag>? namedTags = default)
    {
        var tagSnapshot = namedTags?.ToArray() ?? [];
        if (tagSnapshot.Length > 0)
        {
            if (routing.EventSource is not null)
            {
                // Chronicle's named-tag single-append overload has no definition routing. A wrapper retains both.
                var wrapper = new EventForEventSourceId(eventSourceId, @event)
                {
                    EventSource = routing.EventSource,
                    EventStream = routing.EventStream,
                    EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
                    Subject = routing.Subject,
                    Tags = tags ?? [],
                    NamedTags = tagSnapshot,
                    Occurred = occurred
                };
                return await eventLog.AppendManyWithNamedTags([wrapper], [], concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope> { { eventSourceId, concurrencyScope ?? ConcurrencyScope.NotSet } });
            }

            return await eventLog.AppendWithNamedTags(eventSourceId, @event, tagSnapshot, routing.EventStreamType, routing.EventStreamId, routing.EventSourceType, correlationId: default, tags, concurrencyScope, occurred, routing.Subject);
        }

        return routing.EventSource is not null
            ? await eventLog.Append(routing.EventSource, eventSourceId, @event, routing.EventStream, routing.EventStreamId, correlationId: default, tags, concurrencyScope, occurred, routing.Subject)
            : await eventLog.Append(eventSourceId, @event, routing.EventStreamType, routing.EventStreamId, routing.EventSourceType, correlationId: default, tags, concurrencyScope, occurred, routing.Subject);
    }

    /// <summary>
    /// Appends plain events with command routing and named tags, preserving the untagged overloads.
    /// </summary>
    /// <param name="eventLog">The event log.</param>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="events">The returned events.</param>
    /// <param name="routing">The resolved routing.</param>
    /// <param name="concurrencyScope">The concurrency scope.</param>
    /// <param name="namedTags">The command's named tags.</param>
    /// <returns>The batch append result.</returns>
    internal static Task<AppendManyResult> AppendManyForCommand(
        this IEventLog eventLog,
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        EventRouting routing,
        ConcurrencyScope? concurrencyScope,
        IEnumerable<NamedTag> namedTags)
    {
        var tagSnapshot = namedTags.ToArray();
        if (routing.Subject is not null)
        {
            return AppendSubjectRoutedBatch(eventLog, eventSourceId, events, routing, concurrencyScope, tagSnapshot);
        }

        if (tagSnapshot.Length > 0)
        {
            return AppendNamedTagBatch(eventLog, eventSourceId, events, routing, concurrencyScope, tagSnapshot);
        }

        return routing.EventSource is not null
            ? eventLog.AppendMany(routing.EventSource, eventSourceId, events, routing.EventStream, routing.EventStreamId, correlationId: default, concurrencyScope: concurrencyScope)
            : eventLog.AppendMany(eventSourceId, events, routing.EventStreamType, routing.EventStreamId, routing.EventSourceType, correlationId: default, concurrencyScope: concurrencyScope);
    }

    /// <summary>
    /// Appends resolved wrappers as one batch while retaining per-event tags.
    /// </summary>
    /// <param name="eventLog">The event log.</param>
    /// <param name="wrappers">The resolved event wrappers.</param>
    /// <param name="concurrencyScopes">The scope for every event source id.</param>
    /// <returns>The batch append result.</returns>
    internal static Task<AppendManyResult> AppendRoutedBatch(
        this IEventLog eventLog,
        EventForEventSourceId[] wrappers,
        IDictionary<EventSourceId, ConcurrencyScope> concurrencyScopes) =>
        wrappers.Any(_ => _.NamedTags.Any())
            ? eventLog.AppendManyWithNamedTags(wrappers, [], concurrencyScopes: concurrencyScopes)
            : eventLog.AppendMany(wrappers, concurrencyScopes: concurrencyScopes);

    /// <summary>
    /// Appends resolved wrappers as one batch that requires every supplied guard, including several for one event source id.
    /// </summary>
    /// <param name="eventLog">The event log.</param>
    /// <param name="wrappers">The resolved event wrappers.</param>
    /// <param name="concurrencyScopes">The ordered guards; an event source id repeats once per distinct predicate.</param>
    /// <returns>The batch append result.</returns>
    /// <remarks>
    /// An id with one scope keeps using the dictionary overload; the ordered one is only needed when a label repeats.
    /// </remarks>
    internal static Task<AppendManyResult> AppendRoutedBatch(
        this IEventLog eventLog,
        EventForEventSourceId[] wrappers,
        IReadOnlyList<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        if (concurrencyScopes.Select(_ => _.Key).Distinct().Count() == concurrencyScopes.Count)
        {
            return eventLog.AppendRoutedBatch(wrappers, concurrencyScopes.ToDictionary(_ => _.Key, _ => _.Value));
        }

        return wrappers.Any(_ => _.NamedTags.Any())
            ? eventLog.AppendManyWithNamedTags(wrappers, [], null, null, concurrencyScopes)
            : eventLog.AppendMany(wrappers, null, null, concurrencyScopes);
    }

    /// <summary>
    /// Creates a routed event without adding legacy types to a definition route.
    /// </summary>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="event">The returned event.</param>
    /// <param name="routing">The resolved routing.</param>
    /// <param name="namedTags">The merged named tag snapshot.</param>
    /// <param name="tags">The tags supplied for this event.</param>
    /// <param name="occurred">The occurrence time supplied for this event.</param>
    /// <param name="causation">The optional command causation.</param>
    /// <returns>The event carrying the same routing metadata as an individual append.</returns>
    internal static EventForEventSourceId CreateRoutedEvent(
        EventSourceId eventSourceId,
        object @event,
        EventRouting routing,
        IEnumerable<NamedTag> namedTags,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        Causation? causation = default) =>
        new(eventSourceId, @event, causation)
        {
            EventSource = routing.EventSource,
            EventStream = routing.EventStream,
            EventSourceType = routing.EventSource is null ? routing.EventSourceType ?? EventSourceType.Default : EventSourceType.Default,
            EventStreamType = routing.EventSource is null ? routing.EventStreamType ?? EventStreamType.All : EventStreamType.All,
            EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
            Subject = routing.Subject,
            NamedTags = namedTags,
            Tags = tags ?? [],
            Occurred = occurred
        };

    /// <summary>
    /// Appends a subject-routed batch while retaining each event type's own static tags.
    /// </summary>
    /// <param name="eventLog">The event log.</param>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="events">The returned events.</param>
    /// <param name="routing">The resolved routing.</param>
    /// <param name="concurrencyScope">The concurrency scope.</param>
    /// <param name="namedTags">The command's named tag snapshot.</param>
    /// <returns>The batch append result.</returns>
    static Task<AppendManyResult> AppendSubjectRoutedBatch(
        IEventLog eventLog,
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        EventRouting routing,
        ConcurrencyScope? concurrencyScope,
        NamedTag[] namedTags)
    {
        // Wrapper batches keep static tags per event, just as the subject-routed single appends did.
        var wrappers = events.Select(@event => CreateRoutedEvent(eventSourceId, @event, routing, namedTags)).ToArray();
        var concurrencyScopes = new Dictionary<EventSourceId, ConcurrencyScope> { { eventSourceId, concurrencyScope ?? ConcurrencyScope.NotSet } };

        return eventLog.AppendRoutedBatch(wrappers, concurrencyScopes);
    }

    /// <summary>
    /// Appends a named-tag batch using its definition or legacy routing.
    /// </summary>
    /// <param name="eventLog">The event log.</param>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="events">The returned events.</param>
    /// <param name="routing">The resolved routing.</param>
    /// <param name="concurrencyScope">The concurrency scope.</param>
    /// <param name="namedTags">The command's named tag snapshot.</param>
    /// <returns>The batch append result.</returns>
    static Task<AppendManyResult> AppendNamedTagBatch(
        IEventLog eventLog,
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        EventRouting routing,
        ConcurrencyScope? concurrencyScope,
        NamedTag[] namedTags)
    {
        if (routing.EventSource is not null)
        {
            var eventSnapshot = events.ToArray();

            // Chronicle's definition-routed plain batch applies every event type's static tags to every event.
            var staticTags = eventSnapshot.SelectMany(@event => @event.GetType().GetTags()).Distinct().ToArray();
            var wrappers = eventSnapshot.Select(@event => new EventForEventSourceId(eventSourceId, @event)
            {
                EventSource = routing.EventSource,
                EventStream = routing.EventStream,
                EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
                NamedTags = namedTags
            });
            return eventLog.AppendManyWithNamedTags(wrappers, [], tags: staticTags, concurrencyScopes: new Dictionary<EventSourceId, ConcurrencyScope> { { eventSourceId, concurrencyScope ?? ConcurrencyScope.NotSet } });
        }

        return eventLog.AppendManyWithNamedTags(eventSourceId, events, namedTags, routing.EventStreamType, routing.EventStreamId, routing.EventSourceType, correlationId: default, concurrencyScope: concurrencyScope);
    }

    /// <summary>
    /// Refuses legacy routing to an undeclared stream without changing valid legacy routing into definition routing.
    /// </summary>
    /// <param name="event">The returned wrapper.</param>
    /// <param name="commandContext">The fallback command route.</param>
    /// <param name="eventSources">The registered definitions.</param>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">The known definition does not declare the wrapper-named stream.</exception>
    static void ValidateLegacyRouting(EventForEventSourceId @event, CommandContext commandContext, IEventSources? eventSources)
    {
        if (commandContext.GetEventSource() is null || eventSources is null)
        {
            return;
        }

        if (@event.EventStreamType == EventStreamType.All)
        {
            return;
        }

        var source = @event.EventSourceType != EventSourceType.Default ? @event.EventSourceType : commandContext.GetEventSourceType();
        var definition = eventSources.All.FirstOrDefault(definition => definition.EventSourceType == source);
        if (definition is null)
        {
            return;
        }

        if (!definition.Streams.Any(declared => declared.Name == @event.EventStreamType.Value))
        {
            throw new EventStreamDoesNotBelongToEventSource(definition.Name, @event.EventStreamType.Value);
        }
    }

    static EventForEventSourceId WithRouting(IEventLog eventLog, EventForEventSourceId @event, CommandContext commandContext, EventRouting routing) =>
        new(@event.EventSourceId, @event.Event, eventLog.CreateCommandCausation(commandContext))
        {
            EventStreamType = routing.EventStreamType ?? EventStreamType.All,
            EventStreamId = routing.EventStreamId ?? EventStreamId.Default,
            EventSourceType = routing.EventSourceType ?? EventSourceType.Default,
            Subject = routing.Subject,
            EventSource = routing.EventSource,
            EventStream = routing.EventStream,
            Occurred = @event.Occurred,
            Tags = @event.Tags,
            NamedTags = MergeEventTags(commandContext, @event.NamedTags)
        };
}
