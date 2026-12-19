// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Time.Testing;

namespace Cratis.Arc.EntityFrameworkCore.Observe.for_TrailingEdgeDebouncer.given;

public class a_debouncer_on_a_wall_clock_that_steps_back : Specification
{
    protected static readonly TimeSpan _interval = TimeSpan.FromMilliseconds(50);

    protected FakeTimeProvider _inner;
    protected SteppingWallClock _clock;
    private protected TrailingEdgeDebouncer _debouncer;
    int _invocations;

    protected int Invocations => _invocations;

    void Establish()
    {
        _inner = new FakeTimeProvider();
        _clock = new SteppingWallClock(_inner);
        _debouncer = new TrailingEdgeDebouncer(_interval, () => _invocations++, _ => { }, _clock);
    }

    void Cleanup() => _debouncer.Dispose();

    protected class SteppingWallClock(FakeTimeProvider inner) : TimeProvider
    {
        public TimeSpan WallOffset { get; set; }

        public override long TimestampFrequency => inner.TimestampFrequency;

        public override long GetTimestamp() => inner.GetTimestamp();

        public override DateTimeOffset GetUtcNow() => inner.GetUtcNow() + WallOffset;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            inner.CreateTimer(callback, state, dueTime, period);
    }
}
