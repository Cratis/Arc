// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_partially_handled_tuple_accepted_as_a_wrapper : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    (string, OneOf<int, (string, decimal)>) _tuple;

    void Establish()
    {
        _tuple = ("outer", OneOf<int, (string, decimal)>.FromT1(("inner", 2.5m)));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(_tuple);

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item1).Returns(false);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item2).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), "inner").Returns(false);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_dispatch_the_wrapper_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _tuple.Item2);
    [Fact] void should_not_dispatch_the_decimal_separately() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_not_dispatch_the_string_separately() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), "inner");
    [Fact] void should_return_the_outer_value() => ((CommandResult<string>)_result).Response.ShouldEqual("outer");
}
