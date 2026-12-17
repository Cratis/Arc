// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_an_event_followed_by_a_subject_the_event_handler_depends_on : given.a_command_pipeline_and_a_handler_for_command
{
    sealed record Subject(string Name);

    sealed record Event(string Name);

    const string SubjectKey = "subject";
    bool _eventDispatched;
    bool _subjectDispatched;
    CommandResult _result;

    void Establish()
    {
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((new Event("event"), new Subject("subject")));

        _commandResponseValueHandlers.CanHandle(Arg.Any<CommandContext>(), Arg.Any<object>()).Returns(callInfo =>
            callInfo.Arg<object>() switch
            {
                Event => callInfo.Arg<CommandContext>().Values.ContainsKey(SubjectKey),
                Subject => true,
                _ => false
            });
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
            _eventDispatched |= callInfo.Arg<object>() is Event;
            _subjectDispatched |= callInfo.Arg<object>() is Subject;
            return CommandResult.Success(_correlationId);
        });
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_dispatch_the_event() => _eventDispatched.ShouldBeTrue();
    [Fact] void should_dispatch_the_subject() => _subjectDispatched.ShouldBeTrue();
    [Fact] void should_not_treat_the_subject_as_the_response() => _result.ResponseValue.ShouldBeNull();
}
