// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_one_of_accepted_only_as_a_wrapper : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    OneOf<string, int> _oneOf;

    void Establish()
    {
        _oneOf = OneOf<string, int>.FromT0("Forty two");
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(_oneOf);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), _oneOf).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), "Forty two").Returns(false);
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_have_response_value() => ((CommandResult<string>)_result).Response.ShouldEqual("Forty two");
    [Fact] void should_not_dispatch_the_wrapper() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), _oneOf);
}
