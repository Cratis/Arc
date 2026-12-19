// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_response_without_a_creatable_result : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    (BoundResponse, decimal) _selected;

    void Establish()
    {
        // Simulates ahead-of-time compiled code where no factory exists for the response of the selected tuple.
        CommandResultFactories.Register(typeof(BoundResponse), (_, _) => throw new MissingCommandResultFactory(typeof(BoundResponse), new NotSupportedException()));
        _selected = (new BoundResponse(), 2.5m);
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((3.14, OneOf<int, (BoundResponse, decimal)>.FromT1(_selected)));
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 3.14).Returns(true);
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), 2.5m).Returns(true);
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_keep_the_whole_tuple_as_the_response() => _result.ResponseValue.ShouldEqual(_selected);
    [Fact] void should_not_dispatch_the_inner_value() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), 2.5m);
    [Fact] void should_be_successful() => _result.IsSuccess.ShouldBeTrue();

    public record BoundResponse;
}
