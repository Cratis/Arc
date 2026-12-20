// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_accepted_only_once_the_tuple_is_the_response : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    (string, decimal) _selected;
    OneOf<int, (string, decimal)> _wrapper;

    void Establish()
    {
        _selected = ("inner", 2.5m);
        _wrapper = OneOf<int, (string, decimal)>.FromT1(_selected);
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, _wrapper));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _wrapper).Returns(call => call.Arg<CommandContext>().Response?.Equals(_selected) == true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_dispatch_the_wrapper_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _wrapper);
    [Fact] void should_not_dispatch_the_inner_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_return_the_selected_tuple_as_the_response() => _result.ResponseValue.ShouldEqual(_selected);
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
}
