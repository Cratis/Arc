// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_deeply_nested_one_ofs_around_an_unhandled_value : given.a_command_pipeline_and_a_handler_for_command
{
    const int Depth = 12;
    const string Receipt = "receipt";

    CommandResult _result;
    int _probes;

    void Establish()
    {
        object nested = Receipt;
        for (var level = 0; level < Depth; level++)
        {
            nested = OneOf<object, int>.FromT0(nested);
        }

        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((nested, 42));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(false);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 42).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), 42).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because()
    {
        _result = await _commandPipeline.Execute(_command, _serviceProvider);
        _probes = _commandResponseValueHandlers.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ICommandResponseValueHandlers.CanHandle));
    }

    [Fact] void should_return_the_receipt() => ((CommandResult<string>)_result).Response.ShouldEqual(Receipt);
    [Fact] void should_probe_handlers_linearly_with_the_nesting_depth() => (_probes <= 4 * (Depth + 2)).ShouldBeTrue();
}
