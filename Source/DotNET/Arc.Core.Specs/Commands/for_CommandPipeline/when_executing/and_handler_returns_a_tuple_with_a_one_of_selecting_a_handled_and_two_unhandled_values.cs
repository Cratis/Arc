// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_handled_and_two_unhandled_values : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, OneOf<int, (string, string, decimal)>.FromT1(("a", "b", 2.5m))));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_fail() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_the_multiple_unhandled_values() => _result.ExceptionMessages.ShouldContain(new MultipleUnhandledTupleValues(["a", "b"]).Message);
    [Fact] void should_not_dispatch_any_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), Arg.Any<object>());
}
