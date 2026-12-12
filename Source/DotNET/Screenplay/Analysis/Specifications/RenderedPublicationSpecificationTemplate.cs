// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable MA0136 // The rendered text is compared token by token.

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Renders the fixed, outbound single-delivery scenario from Stage.</summary>
internal static class RenderedPublicationSpecificationTemplate
{
    /// <summary>Renders the class for exact token comparison.</summary>
    /// <param name="name">The scenario class name.</param>
    /// <param name="reactor">The publication reactor type.</param>
    /// <param name="handler">The handler for the delivered event.</param>
    /// <param name="source">The delivered event type.</param>
    /// <param name="target">The published event type.</param>
    /// <param name="eventSource">The literal delivery identity expression.</param>
    /// <param name="inputs">The delivered constructor values.</param>
    /// <param name="fixtures">The hoisted fixture declarations.</param>
    /// <param name="expectations">The ordered payload expectations with their assertion name suffixes.</param>
    /// <returns>The expected class declaration.</returns>
    internal static string Render(
        string name,
        string reactor,
        string handler,
        string source,
        string target,
        string eventSource,
        IEnumerable<string> inputs,
        IEnumerable<string> fixtures,
        IEnumerable<(string Member, string Suffix, string Value)> expectations) => $$"""
        public class {{name}} : global::Cratis.Specifications.Specification
        {
            readonly global::Cratis.Chronicle.IEventStore _store = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.IEventStore>();
            readonly global::Cratis.Chronicle.EventSequences.IEventLog _log = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventLog>();
            readonly global::Cratis.Chronicle.EventSequences.IEventSequence _outbox = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventSequence>();
            readonly global::Cratis.Chronicle.EventSequences.IEventSequence _inbox = global::NSubstitute.Substitute.For<global::Cratis.Chronicle.EventSequences.IEventSequence>();
            readonly global::System.Collections.Generic.List<global::Cratis.Chronicle.Events.AppendedEvent> _history = [];
            readonly global::System.Collections.Generic.List<(global::Cratis.Chronicle.Events.EventSourceId EventSourceId, object Event)> _published = [];
            {{reactor}} _reactor = null!;
            readonly global::System.Collections.Generic.List<global::Cratis.Chronicle.EventSequences.EventForEventSourceId> _produced = [];
            {{string.Join('\n', fixtures)}}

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
                _store.EventTypes.GetEventTypeFor(typeof({{target}})).Returns(typeof({{target}}).GetEventType());
                _store.EventTypes.GetEventTypeFor(typeof({{source}})).Returns(typeof({{source}}).GetEventType());
                _reactor = new {{reactor}}(_store);
            }

            async global::System.Threading.Tasks.Task Because()
            {
                await _reactor.{{handler}}(new {{source}}({{string.Join(", ", inputs)}}), global::Cratis.Chronicle.Events.EventContext.Empty with { EventSourceId = {{eventSource}}, SequenceNumber = new((ulong)_history.Count) });
            }

            [global::Xunit.FactAttribute] void should_produce_exactly_the_expected_events() => _published.Count.ShouldEqual(1);
            [global::Xunit.FactAttribute] void should_not_produce_private_events() => _produced.Count.ShouldEqual(0);
            [global::Xunit.FactAttribute] void should_not_append_directly_to_the_private_log() => _log.DidNotReceiveWithAnyArgs().Append(default!, default!);
            [global::Xunit.FactAttribute] void should_produce_event_1_of_the_expected_type() => (_published[0].Event is {{target}}).ShouldBeTrue();
            {{string.Join('\n', expectations.Select(expectation => Predicate(target, expectation.Member, expectation.Suffix, expectation.Value)))}}
        }
        """;

    static string Predicate(string target, string member, string suffix, string value) =>
        $"[global::Xunit.FactAttribute] void should_produce_event_1_with_{suffix}() => (_published[0].Event is {target} @event && @event.{member} == {value}).ShouldBeTrue();";
}
