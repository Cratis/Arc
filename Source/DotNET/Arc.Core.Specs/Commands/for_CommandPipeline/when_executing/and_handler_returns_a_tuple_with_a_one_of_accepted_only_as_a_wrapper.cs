// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;
using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_accepted_only_as_a_wrapper : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult<string> _result;
    (string, OneOf<string, int>) _tuple;
    string _errorMessage;

    void Establish()
    {
        _tuple = ("Forty two", 42);
        _errorMessage = Guid.NewGuid().ToString();
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(_tuple);

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item1).Returns(false);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _tuple.Item2).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 42).Returns(false);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), _tuple.Item2).Returns(CommandResult.Error(CorrelationId.New(), _errorMessage));
    }

    async Task Because() => _result = (await _commandPipeline.Execute(_command, _serviceProvider)) as CommandResult<string>;

    [Fact] void should_dispatch_the_wrapper_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Is<CommandContext>(ctx => ctx.Response.Equals(_tuple.Item1)), _tuple.Item2);
    [Fact] void should_not_dispatch_the_inner_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 42);
    [Fact] void should_return_the_error_from_the_wrapper_handler() => _result.ExceptionMessages.First().ShouldEqual(_errorMessage);
}
