// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_CommandPipeline_with_events.when_executing;

public class and_a_nested_tuple_contains_event_tags : given.a_command_pipeline_with_tag_handlers
{
    CommandResult _result;

    void Establish()
    {
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((new TestEvent("outer"), (new EventTags(_tags), new TestEvent("inner"))));
        _eventLog.Append(default!, default!).ReturnsForAnyArgs(AppendResult.Success(_correlationId, EventSequenceNumber.First));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_refuse_the_context_update() => (_result.ExceptionResponseCandidate?.Exception).ShouldBeOfExactType<ContextUpdateInSelectedTuple>();
    [Fact] void should_not_append_any_events() => _eventLog.ReceivedCalls().ShouldBeEmpty();
}
