// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.EntityFrameworkCore.Observe;

/// <summary>
/// Debounces rapid <see cref="Signal"/> calls into a leading invocation of <paramref name="callback"/>, followed by
/// exactly one trailing invocation when a call lands inside <paramref name="interval"/> of the last one.
/// </summary>
/// <param name="interval">The window within which a call is coalesced into the trailing invocation.</param>
/// <param name="callback">The action to invoke, at most once per window plus one trailing call.</param>
/// <param name="onCallbackFailed">Receives any exception the callback throws and must not throw itself.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/> to use. Defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>
/// A leading-edge-only debounce drops a call that lands inside the window with nothing scheduled to run later: if
/// the leading call already took its snapshot before the dropped call's change happened, that change is never
/// observed. This type instead guarantees that a call inside the window always results in one more invocation once
/// the window elapses, so a caller depending on the latest state is never left with a stale result.
/// Callbacks are serialized, and none starts after <see cref="Dispose"/> returns.
/// </remarks>
sealed class TrailingEdgeDebouncer(TimeSpan interval, Action callback, Action<Exception> onCallbackFailed, TimeProvider? timeProvider = null) : IDisposable
{
    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly Lock _lock = new();
    readonly Lock _invocationLock = new();

    long? _lastInvocationTimestamp;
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

            if (_lastInvocationTimestamp is long last)
            {
                var elapsed = _timeProvider.GetElapsedTime(last);
                if (elapsed < interval)
                {
                    ScheduleTrailing(interval - elapsed);
                    return;
                }
            }

            _lastInvocationTimestamp = _timeProvider.GetTimestamp();
        }

        Invoke();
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

        lock (_invocationLock)
        {
            // Wait for any in-flight callback before returning.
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
            _lastInvocationTimestamp = _timeProvider.GetTimestamp();
        }

        Invoke();
    }

    void Invoke()
    {
        lock (_invocationLock)
        {
            if (Volatile.Read(ref _disposed))
            {
                return;
            }

            try
            {
                callback();
            }
            catch (Exception ex)
            {
                onCallbackFailed(ex);
            }
        }
    }
}
