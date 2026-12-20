// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_result_selecting_a_system_tuple : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    Tuple<string, decimal> _selected;

    void Establish()
    {
        _selected = Tuple.Create("r", 2.5m);
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, Result<Tuple<string, decimal>, int>.Success(_selected)));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_return_the_whole_system_tuple_as_the_response() => ((CommandResult<Tuple<string, decimal>>)_result).Response.ShouldEqual(_selected);
    [Fact] void should_not_dispatch_a_value_inside_the_system_tuple() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
}
