// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// Debounces rapid <see cref="Signal"/> calls into a leading invocation of <paramref name="callback"/>, followed by
/// exactly one trailing invocation when a call lands inside <paramref name="interval"/> of the last one.
/// </summary>
/// <param name="interval">The window within which a call is coalesced into the trailing invocation.</param>
/// <param name="callback">The action to invoke, at most once per window plus one trailing call.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/> to use. Defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>
/// A leading-edge-only debounce drops a call that lands inside the window with nothing scheduled to run later: if
/// the leading call already took its snapshot before the dropped call's change happened, that change is never
/// observed. This type instead guarantees that a call inside the window always results in one more invocation once
/// the window elapses, so a caller depending on the latest state is never left with a stale result.
/// </remarks>
sealed class TrailingEdgeDebouncer(TimeSpan interval, Action callback, TimeProvider? timeProvider = null) : IDisposable
{
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly Lock _lock = new();

    DateTimeOffset _lastInvocation = DateTimeOffset.MinValue;
    ITimer? _trailingTimer;
    bool _trailingScheduled;
    bool _disposed;

    /// <summary>
    /// Signals that a change happened. Invokes the callback at once when the interval has elapsed since
    /// the last invocation, otherwise schedules a single trailing invocation for when the interval elapses.
    /// </summary>
    public void Signal()
    {
        lock (_lock)
        {
            if (_disposed || _trailingScheduled)
            {
                return;
            }

            var now = _timeProvider.GetUtcNow();
            var elapsed = now - _lastInvocation;
            if (elapsed < interval)
            {
                ScheduleTrailing(interval - elapsed);
                return;
            }

            _lastInvocation = now;
        }

        callback();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _trailingTimer?.Dispose();
            _trailingTimer = null;
        }
    }

    /// <summary>Called holding <see cref="_lock"/>.</summary>
    /// <param name="due">The remaining time until the trailing invocation should fire.</param>
    void ScheduleTrailing(TimeSpan due)
    {
        _trailingScheduled = true;
        if (_trailingTimer is null)
        {
            _trailingTimer = _timeProvider.CreateTimer(_ => OnTrailing(), null, due, Timeout.InfiniteTimeSpan);
        }
        else
        {
            _trailingTimer.Change(due, Timeout.InfiniteTimeSpan);
        }
    }

    void OnTrailing()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _trailingScheduled = false;
            _lastInvocation = _timeProvider.GetUtcNow();
        }

        callback();
    }
}
