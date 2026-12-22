// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Testing.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Events;

namespace Cratis.Arc.Chronicle.Commands.for_CommandScenario.when_handler_returns_enumerable_of_events_for_event_source_id;

public class and_event_sources_are_interleaved : Specification
{
    CommandScenario<BroadcastNotificationCommand> _scenario;
    CommandResult _result;
    EventSourceId _firstRecipientId;
    EventSourceId _secondRecipientId;

    void Establish()
    {
        _firstRecipientId = EventSourceId.New();
        _secondRecipientId = EventSourceId.New();
        _scenario = new CommandScenario<BroadcastNotificationCommand>();
    }

    async Task Because() =>
        _result = await _scenario.Execute(new BroadcastNotificationCommand(
            [_firstRecipientId, _secondRecipientId, _firstRecipientId],
            "Hello!"));

    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_append_the_events_in_the_order_they_were_returned() =>
        _scenario.AppendedEvents
            .OrderBy(append => append.Event.Context.SequenceNumber.Value)
            .Select(append => append.Event.Context.EventSourceId)
            .ShouldEqual([_firstRecipientId, _secondRecipientId, _firstRecipientId]);
}
