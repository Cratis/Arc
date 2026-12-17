// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, OneOf<int, (string, decimal)>.FromT1(("Forty two", 2.5m))));

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_return_the_unhandled_element_of_the_selected_tuple() => _result.ResponseValue.ShouldEqual("Forty two");
    [Fact] void should_handle_the_outer_value_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), 3.14);
    [Fact] void should_handle_the_inner_value_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), 2.5m);
}
