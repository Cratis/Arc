// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_accepted_only_once_a_response_is_set : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        var oneOf = OneOf<int, (string, decimal)>.FromT1(("inner", 2.5m));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(("outer", oneOf));

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), oneOf).Returns(callInfo => callInfo.Arg<CommandContext>().Response is "outer");
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_return_the_outer_value() => _result.ResponseValue.ShouldEqual("outer");
}
