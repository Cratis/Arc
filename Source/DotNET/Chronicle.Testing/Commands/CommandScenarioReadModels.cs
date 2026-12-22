// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Chronicle.ReadModels;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Arc.Chronicle.Testing.Commands;

/// <summary>
/// An <see cref="IReadModels"/> for command scenarios that resolves a read model either from a pinned instance or by
/// projecting seeded events through the read model's own reducer or projection — keyed by event source id.
/// </summary>
/// <param name="foldStore">
/// The testing store whose reducers and projections materialize read models. Its own read models serve the operations
/// that do not resolve an instance by event source id.
/// </param>
/// <param name="eventLog">
/// The event log to materialize read models from, or <see langword="null"/> to materialize them from events seeded through
/// <see cref="SeedEvents"/>. Decision mode passes its single in-process log, so non-decision reads see the same events that
/// protected decision reads fold.
/// </param>
/// <param name="commandLog">The legacy command log whose successful appends are mirrored into a private observation log.</param>
/// <remarks>
/// Seeding events is deliberately type-agnostic: a test states the events that happened for an event source, and any
/// read model a command injects for that source is materialized from those events on demand — mirroring how the real
/// system derives read models from the event log. Pinned instances take precedence when a test wants to assert against
/// a specific read model value directly.
/// </remarks>
internal sealed partial class CommandScenarioReadModels(ScenarioFoldStore foldStore, IEventSequence? eventLog = null, IEventSequence? commandLog = null) : IReadModels, IGivenReadModelInstances, IDisposable
{
    readonly Dictionary<(Type ReadModelType, string EventSourceId), object> _instances = [];
    readonly Dictionary<string, List<object>> _events = [];
    readonly PrivateReadModelObservationLog? _observationLog = commandLog is null ? null : new(commandLog);

    /// <inheritdoc/>
    public IMaterializedReadModels Materialized => Inner.Materialized;

    /// <summary>
    /// Gets the read models of the testing store, resolved per call so the store is not created before something reads through it.
    /// </summary>
    IReadModels Inner => foldStore.Store.ReadModels;

    /// <inheritdoc/>
    bool IGivenReadModelInstances.TryGet(Type readModelType, ReadModelKey key, [NotNullWhen(true)] out object? instance) =>
        _instances.TryGetValue((readModelType, key.Value), out instance);

    /// <summary>
    /// Pins a materialized read model instance for an event source id.
    /// </summary>
    /// <param name="readModelType">The read model type.</param>
    /// <param name="eventSourceId">The event source id to associate the instance with.</param>
    /// <param name="instance">The read model instance.</param>
    public void SeedInstance(Type readModelType, EventSourceId eventSourceId, object instance)
    {
        _instances[(readModelType, eventSourceId.Value)] = instance;
        _pinsChanged.OnNext(_pinsChanged.Value + 1);
    }

    /// <summary>
    /// Seeds events for an event source id that read models are materialized from on demand.
    /// </summary>
    /// <param name="eventSourceId">The event source id the events happened for.</param>
    /// <param name="events">The events to seed.</param>
    public void SeedEvents(EventSourceId eventSourceId, IEnumerable<object> events)
    {
        if (!_events.TryGetValue(eventSourceId.Value, out var seeded))
        {
            seeded = [];
            _events[eventSourceId.Value] = seeded;
        }

        var snapshot = events.ToArray();
        seeded.AddRange(snapshot);
        _observationLog?.Seed(eventSourceId, snapshot);
    }

    /// <inheritdoc/>
    public async Task<object> GetInstanceById(Type readModelType, ReadModelKey key, ReadModelSessionId? sessionId = null)
    {
        if (_instances.TryGetValue((readModelType, key.Value), out var instance))
        {
            return instance;
        }

        var eventSourceId = new EventSourceId(key.Value);
        if (eventLog is not null)
        {
            // Read the scenario's log at resolution time, before any queued competing append. Keep the original
            // contexts: rebuilding them from bare contents would renumber revisions and replace occurrence times.
            var appended = await eventLog.GetFromSequenceNumber(EventSequenceNumber.First, eventSourceId);
            if (appended.Count > 0)
            {
                return (await ReadModelFolds.Materialize(readModelType, foldStore.Store, new ReadModelFoldInput.Appended(appended)))!;
            }
        }
        else if (_events.TryGetValue(eventSourceId.Value, out var events) && events.Count > 0)
        {
            return (await ReadModelFolds.Materialize(readModelType, foldStore.Store, new ReadModelFoldInput.Seeded(eventSourceId, events)))!;
        }

        // Nothing seeded for this event source id, or none of it concerns this read model (the projection yields no
        // instance): the read model does not exist. Command-scoped code can inject a nullable read model and treat null
        // as "does not exist", exactly as in production. We do not fall through to the inner read models, which would
        // require a live Chronicle backing store that a command scenario has not.
        return null!;
    }

    /// <inheritdoc/>
    public async Task<TReadModel> GetInstanceById<TReadModel>(ReadModelKey key, ReadModelSessionId? sessionId = null) =>
        (TReadModel)await GetInstanceById(typeof(TReadModel), key, sessionId);

    /// <inheritdoc/>
    public Task<TReadModel> GetInstanceById<TReadModel>(EventSourceId eventSourceId, EventStreamId eventStreamId) =>
        Inner.GetInstanceById<TReadModel>(eventSourceId, eventStreamId);

    /// <inheritdoc/>
    public Task Register() => Inner.Register();

    /// <inheritdoc/>
    public Task Register<TReadModel>() => Inner.Register<TReadModel>();

    /// <inheritdoc/>
    public Task<IEnumerable<TReadModel>> GetInstances<TReadModel>(EventCount? eventCount = null) => Inner.GetInstances<TReadModel>(eventCount);

    /// <inheritdoc/>
    public Task<IEnumerable<ReadModelSnapshot<TReadModel>>> GetSnapshotsById<TReadModel>(ReadModelKey readModelKey) => Inner.GetSnapshotsById<TReadModel>(readModelKey);

    /// <inheritdoc/>
    public IObservable<ReadModelChangeset<TReadModel>> Watch<TReadModel>() => Inner.Watch<TReadModel>();

    /// <inheritdoc/>
    public IReadModelWatcher<TReadModel> GetWatcherFor<TReadModel>() => Inner.GetWatcherFor<TReadModel>();

    /// <inheritdoc/>
    public Task DehydrateSession(ReadModelSessionId sessionId, Type readModelType, ReadModelKey readModelKey) => Inner.DehydrateSession(sessionId, readModelType, readModelKey);

    /// <inheritdoc/>
    public Task<TReadModel> Release<TReadModel>(TReadModel instance) => Inner.Release(instance);

    /// <inheritdoc/>
    public Task<IEnumerable<TReadModel>> Release<TReadModel>(IEnumerable<TReadModel> instances) => Inner.Release(instances);

    /// <summary>
    /// Checks whether state was seeded in the legacy store and cannot be transferred to decision mode.
    /// </summary>
    /// <returns>True if state has been seeded.</returns>
    internal bool HasSeededState() => _events.Count > 0 || _instances.Count > 0;

    /// <summary>
    /// Checks whether prior events were seeded for a canonical generated identifier.
    /// </summary>
    /// <param name="identifier">The canonical generated identifier.</param>
    /// <returns>True if at least one prior event was seeded for that exact source.</returns>
    internal bool HasSeededEventsFor(string identifier) =>
        _events.TryGetValue(identifier, out var events) && events.Count > 0;
}
