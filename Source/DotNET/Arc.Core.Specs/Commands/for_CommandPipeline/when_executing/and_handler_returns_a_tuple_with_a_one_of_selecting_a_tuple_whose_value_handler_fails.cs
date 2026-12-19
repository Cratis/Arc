// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_whose_value_handler_fails : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, OneOf<int, (string, decimal, long)>.FromT1(("r", 2.5m, 7L)), 9f));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 7L).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 9f).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), 2.5m).Returns<Task<CommandResult>>(_ => throw new InvalidOperationException("The inner value failed"));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_fail() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_have_dispatched_the_value_before_the_wrapper() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), 3.14);
    [Fact] void should_have_attempted_the_failing_value_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_not_dispatch_the_later_inner_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 7L);
    [Fact] void should_not_dispatch_the_later_outer_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 9f);
    [Fact] void should_not_update_the_context_for_the_inner_values() => _commandResponseValueHandlers.DidNotReceive().UpdateContext(Arg.Any<CommandContext>(), Arg.Is<object>(value => value.Equals(2.5m) || value.Equals(7L)));
}
