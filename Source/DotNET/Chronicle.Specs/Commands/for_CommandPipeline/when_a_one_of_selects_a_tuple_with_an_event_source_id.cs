// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;
using OneOf;

namespace Cratis.Arc.Chronicle.Commands.for_CommandPipeline;

public class when_a_one_of_selects_a_tuple_with_an_event_source_id : Specification
{
    readonly EventSourceId _fallback = "fallback";
    readonly EventSourceId _selected = "selected";
    CommandScenario<RecordEvents> _scenario;

    void Establish() => _scenario = new CommandScenario<RecordEvents>();

    async Task Because() => await _scenario.Execute(new RecordEvents(_fallback, _selected));

    async Task Destroy() => await _scenario.DisposeAsync();

    [Fact] void should_append_the_selected_event_only_to_the_selected_source() =>
        SourcesFor("inner").ShouldEqual([_selected]);

    [Fact] void should_append_the_outer_event_only_to_the_fallback_source() =>
        SourcesFor("outer").ShouldEqual([_fallback]);

    IEnumerable<EventSourceId> SourcesFor(string name) => _scenario.AppendedEvents
        .Where(append => append.Event.Content is Recorded recorded && recorded.Name == name)
        .Select(append => append.Event.Context.EventSourceId);

    [EventType("Arc.Chronicle.Specs.SelectedTupleRecorded")]
    public record Recorded(string Name);

    [Command]
    public record RecordEvents(EventSourceId Fallback, EventSourceId Selected) : ICanProvideEventSourceId
    {
        public EventSourceId GetEventSourceId() => Fallback;

        public (Recorded, OneOf<int, (EventSourceId, Recorded)>) Handle() =>
            (new Recorded("outer"), OneOf<int, (EventSourceId, Recorded)>.FromT1((Selected, new Recorded("inner"))));
    }
}
