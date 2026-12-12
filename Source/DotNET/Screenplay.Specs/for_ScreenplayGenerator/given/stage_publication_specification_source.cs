// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>The publication scenario of Stage's PublicEventsCorpus.V9.</summary>
/// <remarks>From Cratis/Stage d4f1b134, reduced to the publication's slice and its source, in contract order.</remarks>
public static class stage_publication_specification_source
{
    /// <summary>Gets the Stage-shaped scenario and the publication it exercises.</summary>
    /// <param name="qualified">Whether framework and application types are fully qualified.</param>
    /// <param name="multiword">Whether the payload includes a multiword property.</param>
    /// <param name="mutate">An optional scenario mutation.</param>
    /// <param name="mutatePublisher">An optional publisher mutation.</param>
    /// <param name="tagged">Whether the output event and append are tagged.</param>
    /// <returns>The source files to analyze.</returns>
    public static (string Path, string Text)[] Files(
        bool qualified = false,
        bool multiword = false,
        Func<string, string>? mutate = null,
        Func<string, string>? mutatePublisher = null,
        bool tagged = false)
    {
        var scenario = qualified ? Qualified : Shortened;
        var files = stage_publication_source.Files(publisher =>
        {
            publisher = publisher.Replace("new global::Library.Shipping.OrderStatus(\"packed\"), @event.Carrier", "@event.Carrier, new global::Library.Shipping.OrderStatus(\"packed\")", StringComparison.Ordinal);
            if (tagged)
            {
                publisher = publisher.Replace("Append(context.EventSourceId, published)", "Append(context.EventSourceId, published, tags: [\"shipping\"])", StringComparison.Ordinal);
            }

            return mutatePublisher is null ? publisher : mutatePublisher(publisher);
        });
        files = files.Select(file => (file.Path, file.Text.Replace(
            "OrderShipped(global::Library.Shipping.OrderStatus Status, string Carrier)",
            "OrderShipped(string Carrier, global::Library.Shipping.OrderStatus Status)",
            StringComparison.Ordinal))).ToArray();
        if (tagged)
        {
            files = files.Select(file => (file.Path, file.Path.EndsWith("/OrderShipped.cs", StringComparison.Ordinal)
                ? file.Text.Replace("public record OrderShipped", "[global::Cratis.Chronicle.TagAttribute(\"shipping\")] public record OrderShipped", StringComparison.Ordinal)
                : file.Text)).ToArray();
        }

        files = [.. files, ("Library/Shipping/PackOrder/PackOrder.cs", PackOrder)];
        if (multiword)
        {
            files = files.Select(file => (file.Path, WithMultiwordProperty(file.Text))).ToArray();
            scenario = WithMultiwordProperty(scenario);
        }

        return [.. files, ("Library/Shipping/OrderId.cs", OrderId),
            (stage_publication_source.PublishPath + "when_publishing_a_packed_order.cs", mutate is null ? scenario : mutate(scenario))];
    }

    static string WithMultiwordProperty(string text) => text.Replace("Carrier", "ShippingCarrier", StringComparison.Ordinal)
        .Replace("_carrier", "_shippingCarrier", StringComparison.Ordinal)
        .Replace("_with_shippingCarrier", "_with_shipping_carrier", StringComparison.Ordinal);

    const string PackOrder = """
        namespace Library.Shipping.PackOrder;

        [global::Cratis.Arc.Commands.ModelBound.CommandAttribute]
        public record PackOrder([global::Cratis.Chronicle.Keys.KeyAttribute] global::Library.Shipping.OrderId OrderId, string Carrier)
        {
            public OrderPacked Handle() => new(Carrier);
        }
        """;

    const string OrderId = """
        namespace Library.Shipping;

        public record OrderId(global::System.Guid Value) : global::Cratis.Chronicle.Events.EventSourceId<global::System.Guid>(Value);
        """;

    const string Shortened = """
        using Cratis.Specifications;
        using Library.Shipping.PackOrder;
        using NSubstitute;
        using Xunit;
        using Cratis.Chronicle;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.EventSequences;
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading.Tasks;
        using StageImport0 = global::System.Collections.Immutable;

        namespace Library.Shipping.PublishOrderShipped.when_publishing_a_packed_order;

        public class when_publishing_a_packed_order : Specification
        {
            readonly IEventStore _store = Substitute.For<IEventStore>();
            readonly IEventLog _log = Substitute.For<IEventLog>();
            readonly IEventSequence _outbox = Substitute.For<IEventSequence>();
            readonly IEventSequence _inbox = Substitute.For<IEventSequence>();
            readonly List<AppendedEvent> _history = [];
            readonly List<(EventSourceId EventSourceId, object Event)> _published = [];
            OrderShippedPublisher _reactor = null!;
            readonly List<EventForEventSourceId> _produced = [];
            static readonly string _carrier = "DHL";
            static readonly OrderId _orderId = new OrderId(Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"));

            void Establish()
            {
                _store.EventLog.Returns(_log);
                _store.GetEventSequence(Arg.Any<EventSequenceId>()).Returns(_inbox);
                _store.GetEventSequence(EventSequenceId.Outbox).Returns(_outbox);
                _inbox.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>()).Returns(call => Task.FromResult<StageImport0::IImmutableList<AppendedEvent>>(StageImport0::ImmutableList.CreateRange(_history.Where(fact => fact.Context.SequenceNumber.Value >= call.Arg<EventSequenceNumber>().Value && (call.ArgAt<IEnumerable<EventType>>(2)?.Contains(fact.Context.EventType) ?? true)))));
                _log.GetForEventSourceIdAndEventTypes(Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>()).Returns(call => Task.FromResult<StageImport0::IImmutableList<AppendedEvent>>(StageImport0::ImmutableList.CreateRange(_history.Where(fact => fact.Context.EventSourceId == call.Arg<EventSourceId>() && call.Arg<IEnumerable<EventType>>().Contains(fact.Context.EventType)))));
                _outbox.GetForEventSourceIdAndEventTypes(Arg.Any<EventSourceId>(), Arg.Any<IEnumerable<EventType>>()).Returns(Task.FromResult<StageImport0::IImmutableList<AppendedEvent>>(StageImport0::ImmutableList<AppendedEvent>.Empty));
                _outbox.Append(Arg.Any<EventSourceId>(), Arg.Any<object>()).Returns(call =>
                {
                    _published.Add((call.Arg<EventSourceId>(), call.Arg<object>()));
                    return Task.FromResult(new AppendResult { SequenceNumber = EventSequenceNumber.First });
                }
                );
                _store.EventTypes.GetEventTypeFor(typeof(OrderShipped)).Returns(typeof(OrderShipped).GetEventType());
                _store.EventTypes.GetEventTypeFor(typeof(OrderPacked)).Returns(typeof(OrderPacked).GetEventType());
                _reactor = new OrderShippedPublisher(_store);
            }

            async Task Because()
            {
                await _reactor.OnOrderPacked(new OrderPacked(_carrier), EventContext.Empty with { EventSourceId = _orderId, SequenceNumber = new((ulong)_history.Count) });
            }

            [Fact] void should_produce_exactly_the_expected_events() => _published.Count.ShouldEqual(1);
            [Fact] void should_not_produce_private_events() => _produced.Count.ShouldEqual(0);
            [Fact] void should_not_append_directly_to_the_private_log() => _log.DidNotReceiveWithAnyArgs().Append(default!, default!);
            [Fact] void should_produce_event_1_of_the_expected_type() => (_published[0].Event is OrderShipped).ShouldBeTrue();
            [Fact] void should_produce_event_1_with_carrier() => (_published[0].Event is OrderShipped @event && @event.Carrier == _carrier).ShouldBeTrue();
            [Fact] void should_produce_event_1_with_status() => (_published[0].Event is OrderShipped @event && @event.Status == new OrderStatus("packed")).ShouldBeTrue();
        }
        """;

    const string Qualified = """
        using Cratis.Specifications;
        using NSubstitute;
        using Cratis.Chronicle.Events;
        using System.Linq;

        namespace Library.Shipping.PublishOrderShipped.when_publishing_a_packed_order;

        public class when_publishing_a_packed_order : global::Cratis.Specifications.Specification
        {
            readonly global::Cratis.Chronicle.IEventStore _store = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.IEventStore>();
            readonly global::Cratis.Chronicle.EventSequences.IEventLog _log = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventLog>();
            readonly global::Cratis.Chronicle.EventSequences.IEventSequence _outbox = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventSequence>();
            readonly global::Cratis.Chronicle.EventSequences.IEventSequence _inbox = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventSequence>();
            readonly global::System.Collections.Generic.List<global::Cratis.Chronicle.Events.AppendedEvent> _history = [];
            readonly global::System.Collections.Generic.List<(global::Cratis.Chronicle.Events.EventSourceId EventSourceId, object Event)> _published = [];
            global::Library.Shipping.PublishOrderShipped.OrderShippedPublisher _reactor = null!;
            readonly global::System.Collections.Generic.List<global::Cratis.Chronicle.EventSequences.EventForEventSourceId> _produced = [];
            static readonly string _carrier = "DHL";
            static readonly global::Library.Shipping.OrderId _orderId = new global::Library.Shipping.OrderId(global::System.Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6"));

            void Establish()
            {
                _store.EventLog.Returns(_log);
                _store.GetEventSequence(global::NSubstitute.Arg.Any<global::Cratis.Chronicle.EventSequences.EventSequenceId>()).Returns(_inbox);
                _store.GetEventSequence(global::Cratis.Chronicle.EventSequences.EventSequenceId.Outbox).Returns(_outbox);
                _inbox.GetFromSequenceNumber(global::NSubstitute.Arg.Any<global::Cratis.Chronicle.Events.EventSequenceNumber>(), global::NSubstitute.Arg.Any<global::Cratis.Chronicle.Events.EventSourceId>(), global::NSubstitute.Arg.Any<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.Events.EventType>>()).Returns(call => global::System.Threading.Tasks.Task.FromResult<global::System.Collections.Immutable.IImmutableList<global::Cratis.Chronicle.Events.AppendedEvent>>(global::System.Collections.Immutable.ImmutableList.CreateRange(_history.Where(fact => fact.Context.SequenceNumber.Value >= call.Arg<global::Cratis.Chronicle.Events.EventSequenceNumber>().Value && (call.ArgAt<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.Events.EventType>>(2)?.Contains(fact.Context.EventType) ?? true)))));
                _log.GetForEventSourceIdAndEventTypes(global::NSubstitute.Arg.Any<global::Cratis.Chronicle.Events.EventSourceId>(), global::NSubstitute.Arg.Any<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.Events.EventType>>()).Returns(call => global::System.Threading.Tasks.Task.FromResult<global::System.Collections.Immutable.IImmutableList<global::Cratis.Chronicle.Events.AppendedEvent>>(global::System.Collections.Immutable.ImmutableList.CreateRange(_history.Where(fact => fact.Context.EventSourceId == call.Arg<global::Cratis.Chronicle.Events.EventSourceId>() && call.Arg<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.Events.EventType>>().Contains(fact.Context.EventType)))));
                _outbox.GetForEventSourceIdAndEventTypes(global::NSubstitute.Arg.Any<global::Cratis.Chronicle.Events.EventSourceId>(), global::NSubstitute.Arg.Any<global::System.Collections.Generic.IEnumerable<global::Cratis.Chronicle.Events.EventType>>()).Returns(global::System.Threading.Tasks.Task.FromResult<global::System.Collections.Immutable.IImmutableList<global::Cratis.Chronicle.Events.AppendedEvent>>(global::System.Collections.Immutable.ImmutableList<global::Cratis.Chronicle.Events.AppendedEvent>.Empty));
                _outbox.Append(global::NSubstitute.Arg.Any<global::Cratis.Chronicle.Events.EventSourceId>(), global::NSubstitute.Arg.Any<object>()).Returns(call =>
                {
                    _published.Add((call.Arg<global::Cratis.Chronicle.Events.EventSourceId>(), call.Arg<object>()));
                    return global::System.Threading.Tasks.Task.FromResult(new global::Cratis.Chronicle.EventSequences.AppendResult { SequenceNumber = global::Cratis.Chronicle.Events.EventSequenceNumber.First });
                }
                );
                _store.EventTypes.GetEventTypeFor(typeof(global::Library.Shipping.PublishOrderShipped.OrderShipped)).Returns(typeof(global::Library.Shipping.PublishOrderShipped.OrderShipped).GetEventType());
                _store.EventTypes.GetEventTypeFor(typeof(global::Library.Shipping.PackOrder.OrderPacked)).Returns(typeof(global::Library.Shipping.PackOrder.OrderPacked).GetEventType());
                _reactor = new global::Library.Shipping.PublishOrderShipped.OrderShippedPublisher(_store);
            }

            async global::System.Threading.Tasks.Task Because()
            {
                await _reactor.OnOrderPacked(new global::Library.Shipping.PackOrder.OrderPacked(_carrier), global::Cratis.Chronicle.Events.EventContext.Empty with { EventSourceId = _orderId, SequenceNumber = new((ulong)_history.Count) });
            }

            [global::Xunit.FactAttribute] void should_produce_exactly_the_expected_events() => _published.Count.ShouldEqual(1);
            [global::Xunit.FactAttribute] void should_not_produce_private_events() => _produced.Count.ShouldEqual(0);
            [global::Xunit.FactAttribute] void should_not_append_directly_to_the_private_log() => _log.DidNotReceiveWithAnyArgs().Append(default!, default!);
            [global::Xunit.FactAttribute] void should_produce_event_1_of_the_expected_type() => (_published[0].Event is global::Library.Shipping.PublishOrderShipped.OrderShipped).ShouldBeTrue();
            [global::Xunit.FactAttribute] void should_produce_event_1_with_carrier() => (_published[0].Event is global::Library.Shipping.PublishOrderShipped.OrderShipped @event && @event.Carrier == _carrier).ShouldBeTrue();
            [global::Xunit.FactAttribute] void should_produce_event_1_with_status() => (_published[0].Event is global::Library.Shipping.PublishOrderShipped.OrderShipped @event && @event.Status == new global::Library.Shipping.OrderStatus("packed")).ShouldBeTrue();
        }
        """;
}
