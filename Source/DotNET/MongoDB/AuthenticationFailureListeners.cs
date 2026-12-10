// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

namespace Cratis.Arc.MongoDB;

/// <summary>
/// Tracks which <see cref="MongoDBConnectionResolutionHooks"/> share which client, without keeping them alive.
/// </summary>
/// <remarks>
/// A scope is registered under one client identity at a time: registering it under a new identity, for example after
/// its sign-in details rotated, removes it from the old one, so a failure on the old client cannot touch it.
/// Registrations are weak, so scopes that are no longer used drop out.
/// </remarks>
internal sealed class AuthenticationFailureListeners
{
    readonly object _lock = new();
    readonly Dictionary<MongoClientIdentity, List<WeakReference<MongoDBConnectionResolutionHooks>>> _listeners = [];
    readonly ConditionalWeakTable<MongoDBConnectionResolutionHooks, MongoClientIdentity> _registered = [];

    /// <summary>
    /// Register a listener for a client identity, moving it away from any identity it was registered under before.
    /// </summary>
    /// <param name="identity">The <see cref="MongoClientIdentity"/> of the client.</param>
    /// <param name="hooks">The <see cref="MongoDBConnectionResolutionHooks"/> to notify.</param>
    public void Register(MongoClientIdentity identity, MongoDBConnectionResolutionHooks hooks)
    {
        lock (_lock)
        {
            if (_registered.TryGetValue(hooks, out var previous))
            {
                if (previous == identity)
                {
                    return;
                }

                Remove(previous, hooks);
                _registered.Remove(hooks);
            }

            _registered.Add(hooks, identity);
            if (!_listeners.TryGetValue(identity, out var list))
            {
                _listeners[identity] = list = [];
            }

            list.Add(new(hooks));
        }
    }

    /// <summary>
    /// Get the live listeners of a client identity.
    /// </summary>
    /// <param name="identity">The <see cref="MongoClientIdentity"/> of the client.</param>
    /// <returns>A snapshot of the listeners.</returns>
    public IReadOnlyList<MongoDBConnectionResolutionHooks> For(MongoClientIdentity identity)
    {
        lock (_lock)
        {
            if (!_listeners.TryGetValue(identity, out var list))
            {
                return [];
            }

            list.RemoveAll(weak => !weak.TryGetTarget(out _));
            if (list.Count == 0)
            {
                _listeners.Remove(identity);
                return [];
            }

            return [.. list.Select(weak => weak.TryGetTarget(out var hooks) ? hooks : null).OfType<MongoDBConnectionResolutionHooks>()];
        }
    }

    void Remove(MongoClientIdentity identity, MongoDBConnectionResolutionHooks hooks)
    {
        if (!_listeners.TryGetValue(identity, out var list))
        {
            return;
        }

        list.RemoveAll(weak => !weak.TryGetTarget(out var target) || ReferenceEquals(target, hooks));
        if (list.Count == 0)
        {
            _listeners.Remove(identity);
        }
    }
}
