// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_subject_an_event_and_a_one_of_selecting_a_subject : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult _result;
    CommandContext _handlerContext;

    void Establish()
    {
        var selected = OneOf<Subject, int>.FromT0(new Subject("inner"));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns(call =>
        {
            _handlerContext = call.Arg<CommandContext>();
            return (new Subject("outer"), new Event("outer-event"), selected);
        });
        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(call => call[1] is Subject or Event);
        _commandResponseValueHandlers
            .When(handlers => handlers.UpdateContext(Arg.Any<CommandContext>(), Arg.Any<object>()))
            .Do(call =>
            {
                if (call[1] is Subject subject)
                {
                    ((CommandContext)call[0]).Values["subject"] = subject.Name;
                }
            });
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(CommandResult.Success(_correlationId));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_not_update_the_context_for_the_inner_subject() => _handlerContext.Values["subject"].ShouldEqual("outer");
    [Fact] void should_refuse_the_context_update() => (_result.ExceptionResponseCandidate?.Exception).ShouldBeOfExactType<ContextUpdateInSelectedTuple>();
    [Fact] Task should_not_dispatch_any_values() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), Arg.Any<object>());

    public record Subject(string Name);
    public record Event(string Name);
}
