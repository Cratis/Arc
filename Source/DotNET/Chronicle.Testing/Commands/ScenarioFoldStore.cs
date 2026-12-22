// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Testing;
using Cratis.Chronicle.Testing.Events;

namespace Cratis.Arc.Chronicle.Testing.Commands;

/// <summary>
/// Holds the testing store whose reducers and projections fold read models for one scenario.
/// </summary>
/// <remarks>
/// The store is created on first use, so a scenario that never resolves a read model does not pay for one.
/// A store created here is disposed once, and none is created after the scenario is disposed.
/// </remarks>
internal sealed class ScenarioFoldStore : IDisposable
{
    readonly Lock _lock = new();
    readonly Lazy<EventStoreForTesting> _store;
    readonly bool _ownsStore;
    bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioFoldStore"/> class with a store of its own.
    /// </summary>
    public ScenarioFoldStore()
    {
        _store = new(() => new EventStoreForTesting(serviceProvider: null, Defaults.Instance.ClientArtifactsProvider));
        _ownsStore = true;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScenarioFoldStore"/> class that borrows an existing store.
    /// </summary>
    /// <param name="store">The store to fold in. The caller keeps ownership of it.</param>
    public ScenarioFoldStore(EventStoreForTesting store) => _store = new(store);

    /// <summary>
    /// Gets the store, creating it on first use.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The scenario that owns the store has been disposed.</exception>
    public EventStoreForTesting Store
    {
        get
        {
            lock (_lock)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                var store = _store.Value;
                if (_disposed)
                {
                    // Creating the store runs application code, such as constraint definitions, which can dispose the scenario.
                    store.Dispose();
                    throw new ObjectDisposedException(nameof(ScenarioFoldStore));
                }

                return store;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the store exists.
    /// </summary>
    public bool IsCreated
    {
        get
        {
            lock (_lock)
            {
                return _store.IsValueCreated;
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed || !_ownsStore)
            {
                return;
            }

            _disposed = true;
            if (_store.IsValueCreated)
            {
                _store.Value.Dispose();
            }
        }
    }
}
