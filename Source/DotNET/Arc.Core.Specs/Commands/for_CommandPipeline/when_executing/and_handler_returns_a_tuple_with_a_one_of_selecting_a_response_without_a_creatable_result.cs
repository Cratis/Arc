// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_response_without_a_creatable_result : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;

    void Establish()
    {
        // Simulates ahead-of-time compiled code where no factory exists for the response of the selected tuple.
        CommandResultFactories.Register(typeof(BoundResponse), (_, _) => throw new MissingCommandResultFactory(typeof(BoundResponse), new NotSupportedException()));
        var selected = OneOf<int, (BoundResponse, decimal)>.FromT1((new BoundResponse(), 2.5m));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, selected));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_report_the_missing_result_factory() => (_result.ExceptionResponseCandidate?.Exception).ShouldBeOfExactType<MissingCommandResultFactory>();
    [Fact] Task should_not_dispatch_any_values() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), Arg.Any<object>());

    public record BoundResponse;
}
