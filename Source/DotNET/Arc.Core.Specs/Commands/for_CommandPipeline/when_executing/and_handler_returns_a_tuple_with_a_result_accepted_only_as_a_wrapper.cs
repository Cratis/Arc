// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Monads;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_result_accepted_only_as_a_wrapper : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    (string, Result<int, string>) _tuple;

    void Establish()
    {
        _tuple = ("Forty two", Result<int, string>.Success(42));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(_tuple);

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item1).Returns(false);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item2).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 42).Returns(false);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), _tuple.Item2).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_dispatch_the_wrapper_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _tuple.Item2);
    [Fact] void should_not_dispatch_the_inner_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 42);
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_pass_the_response_to_the_wrapper_handler() => _commandResponseValueHandlers.Received(1).Handle(Arg.Is<CommandContext>(ctx => ctx.Response.Equals(_tuple.Item1)), _tuple.Item2);
    [Fact] void should_return_the_response() => ((CommandResult<string>)_result).Response.ShouldEqual(_tuple.Item1);
}
