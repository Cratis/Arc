// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_base_that_is_also_a_tuple : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        var choice = new Choice(OneOf<(string, decimal), int>.FromT0(("r", 2.5m)));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, choice));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), "unrelated").Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_return_the_unhandled_value_of_the_active_value_as_the_response() => ((CommandResult<string>)_result).Response.ShouldEqual("r");
    [Fact] void should_handle_the_inner_value_once() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_not_probe_the_tuple_view() => _commandResponseValueHandlers.DidNotReceive().CanHandle(Arg.Any<CommandContext>(), "unrelated");
    [Fact] void should_not_dispatch_the_tuple_view() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), "unrelated");

    public class Choice(OneOf<(string, decimal), int> input) : OneOfBase<(string, decimal), int>(input), ITuple
    {
        public int Length => 1;

        public object this[int index] => "unrelated";
    }
}
