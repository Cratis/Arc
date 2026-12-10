// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.for_OperationContextScope;

public class when_beginning_at_a_supplied_receipt : Specification
{
    readonly DateTimeOffset _supplied = new(2026, 2, 2, 0, 30, 0, TimeSpan.FromHours(2));
    readonly DateTimeOffset _outer = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);
    readonly DateTimeOffset _clock = new(2026, 2, 4, 4, 5, 6, TimeSpan.Zero);
    readonly OperationContextAccessor _accessor = new();
    IServiceProvider _outerServices;
    IServiceProvider _clockServices;
    DateTimeOffset? _first;
    DateTimeOffset? _sibling;
    DateTimeOffset? _nested;
    DateTimeOffset? _restored;
    DateTimeOffset? _newEntry;
    DateTimeOffset? _after;

    void Establish()
    {
        _outerServices = ServicesAt(_outer);
        _clockServices = ServicesAt(_clock);
    }

    async Task Because()
    {
        using (OperationContextScope.Begin(_outerServices))
        using (OperationContextScope.ForwardTransportReceipt())
        using (OperationContextScope.BeginPipeline(_outerServices))
        {
            using (OperationContextScope.BeginReceivedAt(_supplied))
            {
                _first = await EnterPipeline(enterNested: true);
                _sibling = await EnterPipeline();
            }
            _restored = _accessor.ReceivedAt;
            _newEntry = await EnterPipeline();
        }
        _after = _accessor.ReceivedAt;
    }

    [Fact] void should_share_the_supplied_utc_receipt_across_sibling_entries() =>
        (_first, _sibling).ShouldEqual((_supplied.ToUniversalTime(), _supplied.ToUniversalTime()));
    [Fact] void should_normalize_the_receipt_offset_to_utc() => _first!.Value.Offset.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_capture_a_fresh_receipt_inside_an_entry() => _nested.ShouldEqual(_clock);
    [Fact] void should_restore_the_outer_receipt_and_entry() => (_restored, _newEntry).ShouldEqual((_outer, _clock));
    [Fact] void should_clear_the_receipt_after_dispatch() => _after.ShouldBeNull();

    async Task<DateTimeOffset?> EnterPipeline(bool enterNested = false)
    {
        using var entry = OperationContextScope.BeginPipeline(_clockServices);
        await Task.Yield();
        if (enterNested)
        {
            _nested = await EnterPipeline();
        }
        return _accessor.ReceivedAt;
    }

    static IServiceProvider ServicesAt(DateTimeOffset instant)
    {
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(instant);
        var services = Substitute.For<IServiceProvider>();
        services.GetService(typeof(TimeProvider)).Returns(clock);
        return services;
    }
}
