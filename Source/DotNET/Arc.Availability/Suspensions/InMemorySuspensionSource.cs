// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Availability.Audiences;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Availability.Suspensions;

/// <summary>
/// An in-memory <see cref="ISuspensionSource"/>.
/// </summary>
/// <remarks>
/// Only the last decision per level, tenant or user and path is kept, so the last one made wins even when the clock moves back between two decisions.
/// </remarks>
[IgnoreConvention]
public class InMemorySuspensionSource : ISuspensionSource
{
    readonly Lock _lock = new();
    readonly Dictionary<(AudienceLevel Level, string? Key, string Path), PartSuspensionDecision> _decisions = [];
    readonly List<Func<SuspensionChange, ValueTask>> _handlers = [];
    readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="InMemorySuspensionSource"/> class.
    /// </summary>
    public InMemorySuspensionSource()
        : this(TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="InMemorySuspensionSource"/> class.
    /// </summary>
    /// <param name="time">The <see cref="TimeProvider"/> that stamps each decision.</param>
    public InMemorySuspensionSource(TimeProvider time) => _time = time;

    /// <summary>
    /// Suspends a part.
    /// </summary>
    /// <param name="level">The <see cref="AudienceLevel"/> to suspend at.</param>
    /// <param name="key">The tenant or user; ignored for the system level.</param>
    /// <param name="path">The module, feature, slice or part path, see <see cref="PartPaths"/>.</param>
    /// <returns>An awaitable task.</returns>
    public Task Suspend(AudienceLevel level, string? key, string path) => Decide(level, key, path, true);

    /// <summary>
    /// Resumes a part.
    /// </summary>
    /// <param name="level">The <see cref="AudienceLevel"/> to resume at.</param>
    /// <param name="key">The tenant or user; ignored for the system level.</param>
    /// <param name="path">The module, feature, slice or part path, see <see cref="PartPaths"/>.</param>
    /// <returns>An awaitable task.</returns>
    public Task Resume(AudienceLevel level, string? key, string path) => Decide(level, key, path, false);

    /// <inheritdoc/>
    public ValueTask<IReadOnlyCollection<PartSuspensionDecision>> GetDecisions(AudienceSubject subject, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            IReadOnlyCollection<PartSuspensionDecision> result = [.. _decisions.Where(_ => IsFor(subject, _.Key.Level, _.Key.Key)).Select(_ => _.Value)];
            return ValueTask.FromResult(result);
        }
    }

    /// <inheritdoc/>
    public IDisposable OnChanged(Func<SuspensionChange, ValueTask> handler)
    {
        lock (_lock)
        {
            _handlers.Add(handler);
        }

        return new Subscription(() =>
        {
            lock (_lock)
            {
                _handlers.Remove(handler);
            }
        });
    }

    static bool IsFor(AudienceSubject subject, AudienceLevel level, string? key) => level switch
    {
        AudienceLevel.Tenant => subject.Tenant is not null && subject.Tenant == key,
        AudienceLevel.User => subject.User is not null && subject.User == key,
        AudienceLevel.System => subject.IsSystem,
        AudienceLevel.Rehearsal => subject.Rehearsal is not null && string.Equals(subject.Rehearsal, key, StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    async Task Decide(AudienceLevel level, string? key, string path, bool suspended)
    {
        Func<SuspensionChange, ValueTask>[] handlers;
        var effectiveKey = level == AudienceLevel.System ? null : key;

        // Rehearsal names match without regard to case, so one rehearsal keeps one decision per path.
        var storedKey = level == AudienceLevel.Rehearsal ? effectiveKey?.ToUpperInvariant() : effectiveKey;
        lock (_lock)
        {
            _decisions[(level, storedKey, path)] = new PartSuspensionDecision(path, level, suspended, _time.GetUtcNow());
            handlers = [.. _handlers];
        }

        var change = new SuspensionChange(level, effectiveKey);
        foreach (var handler in handlers)
        {
            await handler(change);
        }
    }

    sealed class Subscription(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
