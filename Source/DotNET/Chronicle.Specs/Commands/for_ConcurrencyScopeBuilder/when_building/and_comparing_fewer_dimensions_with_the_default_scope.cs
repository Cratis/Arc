// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Commands.for_ConcurrencyScopeBuilder.when_building;

/// <summary>
/// An unscoped append asks the strategy for the event source id and every routing value it is written with. A scope
/// naming fewer of them is checked against events that default check never sees.
/// </summary>
public class and_comparing_fewer_dimensions_with_the_default_scope : given.a_concurrency_scope_builder
{
    static readonly EventStreamType _streamType = "Transactions";

    IConcurrencyScopeStrategy _real;
    ConcurrencyScope _default;
    ConcurrencyScope _narrowedLess;

    void Establish()
    {
        // Position 1 is in the routed stream, position 2 in another stream of the same event source.
        (EventSequenceNumber Position, EventStreamType Stream)[] log = [(1UL, _streamType), (2UL, "Other")];
        var sequence = Substitute.For<IEventSequence>();
        sequence.GetTailSequenceNumber(
                Arg.Any<EventSourceId?>(),
                Arg.Any<EventSourceType?>(),
                Arg.Any<EventStreamType?>(),
                Arg.Any<EventStreamId?>(),
                Arg.Any<IEnumerable<EventType>?>())
            .Returns(call => log.Last(_ => call.ArgAt<EventStreamType?>(2) is not { } stream || _.Stream == stream).Position);
        _real = new OptimisticConcurrencyStrategy(sequence);
    }

    async Task Because()
    {
        var values = new CommandContextValues
        {
            [WellKnownCommandContextKeys.EventSourceType] = (EventSourceType)EventSourceTypeValue,
            [WellKnownCommandContextKeys.EventStreamType] = _streamType
        };
        var command = new CommandScopedForConcurrency();
        _default = await _real.GetScope(_eventSourceId, _streamType, EventStreamId.Default, EventSourceTypeValue);
        _narrowedLess = (await ConcurrencyScopeBuilder.BuildFor(new(CorrelationId.New(), command.GetType(), command, [], values, null), _real, _eventSourceId))!;
    }

    [Fact] void should_narrow_the_default_on_the_routed_stream() => _default.EventStreamType.ShouldEqual(_streamType);
    [Fact] void should_leave_the_stream_out_of_the_declared_scope() => _narrowedLess.EventStreamType.ShouldBeNull();
    [Fact] void should_not_see_the_other_stream_by_default() => _default.SequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_cover_the_other_stream_with_fewer_dimensions() => _narrowedLess.SequenceNumber.ShouldEqual((EventSequenceNumber)2UL);
}
