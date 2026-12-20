// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_that_nests_a_one_of : given.a_command_pipeline_and_a_handler_for_command
{
    readonly List<object> _handled = [];
    CommandResult _result;

    void Establish()
    {
        var nested = OneOf<int, (string, long)>.FromT1(("r", 7L));
        var selected = OneOf<int, (decimal, OneOf<int, (string, long)>)>.FromT1((2.5m, nested));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, selected));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 7L).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>())
            .Returns(call =>
            {
                _handled.Add(call[1]);
                return CommandResult.Success(_correlationId);
            });
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_dispatch_the_values_in_order() => _handled.ShouldContainOnly(3.14, 2.5m, 7L);
    [Fact] void should_dispatch_the_outer_value_first() => _handled[0].ShouldEqual(3.14);
    [Fact] void should_dispatch_the_nested_value_last() => _handled[2].ShouldEqual(7L);
    [Fact] void should_return_the_remaining_value_as_the_response() => ((CommandResult<string>)_result).Response.ShouldEqual("r");
}
