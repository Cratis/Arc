// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Time.Testing;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.given;

public class a_debouncer : Specification
{
    protected static readonly TimeSpan _interval = TimeSpan.FromMilliseconds(50);

    protected FakeTimeProvider _time;
    private protected TrailingEdgeDebouncer _debouncer;
    int _invocations;

    protected int Invocations => Volatile.Read(ref _invocations);

    void Establish()
    {
        _time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
        _debouncer = new TrailingEdgeDebouncer(_interval, OnCallback, _time);
    }

    void Cleanup() => _debouncer.Dispose();

    void OnCallback() => Interlocked.Increment(ref _invocations);
}
