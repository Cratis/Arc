// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.DependencyInjection;

namespace Cratis.Arc.Connections;

/// <summary>
/// Represents an <see cref="ICachingConnectionResolver"/> that keeps resolved connections in memory.
/// </summary>
/// <remarks>
/// Entries are keyed by the request — storage, purpose and scope — never by credentials, and are kept until the
/// <see cref="ResolvedConnection.ExpiresAt"/> the resolver gave, less a minute of margin, or for the configured duration
/// when it gave none. Concurrent requests for the same key share one resolution. A failed resolution is not kept.
/// <para>
/// The cache is bounded by the configured capacity. Admitting an entry beyond it first drops the expired entries and then
/// the ones that expire soonest. A resolution still in progress is never dropped, so requests waiting on it keep sharing
/// it, which can briefly take the cache past its capacity. Expired entries are also dropped on a timer, whether or not
/// their keys are requested again; it runs every cache duration, but no more than once a minute and at least once an hour.
/// </para>
/// </remarks>
[IgnoreConvention]
public class CachingConnectionResolver : ICachingConnectionResolver
{
    /// <summary>
    /// The number of resolved connections kept when no capacity is given.
    /// </summary>
    public const int DefaultCapacity = 10_000;

    /// <summary>
    /// The margin before <see cref="ResolvedConnection.ExpiresAt"/> at which a resolution is renewed.
    /// </summary>
    public static readonly TimeSpan ExpiryMargin = TimeSpan.FromMinutes(1);

    static readonly TimeSpan _shortestSweepInterval = ExpiryMargin;
    static readonly TimeSpan _longestSweepInterval = TimeSpan.FromHours(1);

    readonly ConcurrentDictionary<string, Lazy<Task<Entry>>> _entries = new();
    readonly IConnectionResolver _inner;
    readonly TimeSpan _cacheDuration;
    readonly TimeProvider _timeProvider;
    readonly int _capacity;

    /// <summary>
    /// Initializes a new instance of the <see cref="CachingConnectionResolver"/> class that keeps up to
    /// <see cref="DefaultCapacity"/> resolved connections.
    /// </summary>
    /// <param name="inner">The <see cref="IConnectionResolver"/> to resolve through.</param>
    /// <param name="cacheDuration">How long to keep a resolution without an expiry.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> for the current time.</param>
    public CachingConnectionResolver(IConnectionResolver inner, TimeSpan cacheDuration, TimeProvider timeProvider)
        : this(inner, cacheDuration, timeProvider, DefaultCapacity)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CachingConnectionResolver"/> class.
    /// </summary>
    /// <param name="inner">The <see cref="IConnectionResolver"/> to resolve through.</param>
    /// <param name="cacheDuration">How long to keep a resolution without an expiry.</param>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> for the current time and the eviction timer.</param>
    /// <param name="capacity">The number of resolved connections to keep, at least one.</param>
    /// <exception cref="ArgumentOutOfRangeException">The capacity is less than one.</exception>
    public CachingConnectionResolver(IConnectionResolver inner, TimeSpan cacheDuration, TimeProvider timeProvider, int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _inner = inner;
        _cacheDuration = cacheDuration;
        _timeProvider = timeProvider;
        _capacity = capacity;

        if (cacheDuration > TimeSpan.Zero)
        {
            ExpirySweep.Start(this, timeProvider, SweepIntervalFor(cacheDuration));
        }
    }

    /// <summary>
    /// Gets the number of entries the cache holds, including resolutions in progress.
    /// </summary>
    internal int Count => _entries.Count;

    /// <inheritdoc/>
    public async Task<ResolvedConnection> Resolve(ConnectionRequest request, CancellationToken cancellationToken = default)
    {
        if (_cacheDuration <= TimeSpan.Zero)
        {
            return await _inner.Resolve(request, cancellationToken);
        }

        var key = request.ToKey();
        var (source, entry) = await GetOrResolve(key, request, cancellationToken);
        if (entry.ValidUntil > _timeProvider.GetUtcNow())
        {
            return entry.Connection;
        }

        // Renew once. What comes back is used even when it is already within the expiry margin, rather than asking the
        // resolver again in a loop for a credential it cannot make last longer.
        _entries.TryRemove(new(key, source));
        (_, entry) = await GetOrResolve(key, request, cancellationToken);
        return entry.Connection;
    }

    /// <inheritdoc/>
    public void Invalidate(ConnectionRequest request) => _entries.TryRemove(request.ToKey(), out _);

    static TimeSpan SweepIntervalFor(TimeSpan cacheDuration) =>
        cacheDuration < _shortestSweepInterval ? _shortestSweepInterval :
        cacheDuration > _longestSweepInterval ? _longestSweepInterval :
        cacheDuration;

    static bool IsResolved(Lazy<Task<Entry>> source) => source.IsValueCreated && source.Value.IsCompletedSuccessfully;

    static bool HasFailed(Lazy<Task<Entry>> source) => source.IsValueCreated && (source.Value.IsFaulted || source.Value.IsCanceled);

    static bool HasExpired(Lazy<Task<Entry>> source, DateTimeOffset now) => IsResolved(source) && source.Value.Result.ValidUntil <= now;

    async Task<(Lazy<Task<Entry>> Source, Entry Entry)> GetOrResolve(string key, ConnectionRequest request, CancellationToken cancellationToken)
    {
        var lazy = EntryFor(key, request);
        try
        {
            return (lazy, await lazy.Value.WaitAsync(cancellationToken));
        }
        catch when (lazy.Value.IsFaulted || lazy.Value.IsCanceled)
        {
            _entries.TryRemove(new(key, lazy));
            throw;
        }
    }

    Lazy<Task<Entry>> EntryFor(string key, ConnectionRequest request)
    {
        if (_entries.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var created = new Lazy<Task<Entry>>(() => ResolveEntry(request));
        var entry = _entries.GetOrAdd(key, created);
        if (ReferenceEquals(entry, created))
        {
            MakeRoom();
        }

        return entry;
    }

    void MakeRoom()
    {
        if (_entries.Count <= _capacity)
        {
            return;
        }

        EvictExpired();
        var excess = _entries.Count - _capacity;
        if (excess <= 0)
        {
            return;
        }

        var soonestToExpire = _entries
            .Where(_ => IsResolved(_.Value))
            .OrderBy(_ => _.Value.Value.Result.ValidUntil)
            .Take(excess)
            .ToArray();
        Array.ForEach(soonestToExpire, _ => _entries.TryRemove(_));
    }

    void EvictExpired()
    {
        var now = _timeProvider.GetUtcNow();
        foreach (var pair in _entries)
        {
            if (HasFailed(pair.Value) || HasExpired(pair.Value, now))
            {
                _entries.TryRemove(pair);
            }
        }
    }

    async Task<Entry> ResolveEntry(ConnectionRequest request)
    {
        var connection = await _inner.Resolve(request, CancellationToken.None);
        var validUntil = connection.ExpiresAt is { } expiresAt
            ? expiresAt - ExpiryMargin
            : _timeProvider.GetUtcNow() + _cacheDuration;
        return new(connection, validUntil);
    }

    sealed record Entry(ResolvedConnection Connection, DateTimeOffset ValidUntil);

    /// <summary>
    /// Drops expired entries on a timer. It holds the cache weakly, so the timer does not keep an unused cache alive,
    /// and stops once the cache is gone.
    /// </summary>
    sealed class ExpirySweep
    {
        readonly WeakReference<CachingConnectionResolver> _resolver;
        ITimer? _timer;

        ExpirySweep(CachingConnectionResolver resolver) => _resolver = new(resolver);

        internal static void Start(CachingConnectionResolver resolver, TimeProvider timeProvider, TimeSpan interval)
        {
            var sweep = new ExpirySweep(resolver);
            sweep._timer = timeProvider.CreateTimer(static state => ((ExpirySweep)state!).Run(), sweep, interval, interval);
        }

        void Run()
        {
            if (_resolver.TryGetTarget(out var resolver))
            {
                resolver.EvictExpired();
                return;
            }

            _timer?.Dispose();
        }
    }
}
