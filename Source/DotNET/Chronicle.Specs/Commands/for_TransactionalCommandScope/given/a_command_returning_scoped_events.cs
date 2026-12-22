// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;

public class a_command_returning_scoped_events : for_CommandActionFilter_with_transactional_scope.given.a_controller_invoking_the_pipeline
{
    protected EventSourceId _source;

    void Establish()
    {
        _source = EventSourceId.New();
        var handler = new EventsWithConcurrencyScopesCommandResponseValueHandler(_store.GetEventSequence(EventSequenceId.Log) as IEventLog, Substitute.For<IEventSources>());
        _responseHandlers.CanHandle(Arg.Any<CommandContext>(), Arg.Any<EventsWithConcurrencyScopes>()).Returns(true);
        _responseHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<EventsWithConcurrencyScopes>())
            .Returns(call => handler.Handle(call.Arg<CommandContext>(), call.Arg<EventsWithConcurrencyScopes>()));
        _handle = _ => Task.FromResult<object?>(new EventsWithConcurrencyScopes(
            [new(_source, new object())],
            [new KeyValuePair<EventSourceId, ConcurrencyScope>(_source, new(EventSequenceNumber.BeforeFirst, EventSourceId: _source))]));
    }
}
