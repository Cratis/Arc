// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_tuple_with_a_one_of_selecting_a_tuple_followed_by_an_outer_value : given.a_command_pipeline_and_a_handler_for_command
{
    sealed record Subject(string Name);

    sealed record Event(string Name);

    const string SubjectKey = "subject";
    string? _subjectWhenEventDispatched;
    CommandResult _result;

    void Establish()
    {
        var oneOf = OneOf<int, (Subject, Event)>.FromT1((new Subject("inner"), new Event("event")));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((oneOf, new Subject("outer")));

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(callInfo => callInfo.Arg<object>() is not IOneOf);
        _commandResponseValueHandlers
            .When(_ => _.UpdateContext(Arg.Any<CommandContext>(), Arg.Any<object>()))
            .Do(callInfo =>
            {
                if (callInfo.Arg<object>() is Subject subject)
                {
                    callInfo.Arg<CommandContext>().Values[SubjectKey] = subject.Name;
                }
            });
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(callInfo =>
        {
            if (callInfo.Arg<object>() is Event)
            {
                _subjectWhenEventDispatched = callInfo.Arg<CommandContext>().Values[SubjectKey] as string;
            }

            return CommandResult.Success(_correlationId);
        });
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_dispatch_the_event_with_the_outer_subject() => _subjectWhenEventDispatched.ShouldEqual("outer");
}
