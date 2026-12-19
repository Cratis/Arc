// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_without_handled_values : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    (string, string) _selected;

    void Establish()
    {
        _selected = ("a", "b");
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, OneOf<int, (string, string)>.FromT1(_selected)));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_return_the_whole_tuple_as_the_response() => _result.ResponseValue.ShouldEqual(_selected);
    [Fact] void should_only_dispatch_the_outer_value() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), Arg.Any<object>());
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
}
