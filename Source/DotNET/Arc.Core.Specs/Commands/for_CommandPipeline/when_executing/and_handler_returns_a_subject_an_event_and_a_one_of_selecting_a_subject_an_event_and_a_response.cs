// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using OneOf;

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_handler_returns_a_subject_an_event_and_a_one_of_selecting_a_subject_an_event_and_a_response : given.a_command_pipeline_and_a_handler_for_command
{
    readonly Dictionary<string, string> _subjectSeenBy = [];
    CommandResult _result;
    Subject _innerSubject;
    Receipt _receipt;

    void Establish()
    {
        _innerSubject = new("inner");
        _receipt = new("42");
        EstablishHandlers();
        var selected = OneOf<int, (Subject, Event, Receipt)>.FromT1((_innerSubject, new Event("inner-event"), _receipt));
        _commandHandler.Handle(Arg.Any<CommandContext>()).Returns((new Subject("outer"), new Event("outer-event"), selected));
    }

    async Task Because() => _result = await _commandPipeline.Execute(_command, _serviceProvider);

    [Fact] void should_dispatch_the_outer_event_under_the_outer_subject() => _subjectSeenBy["outer-event"].ShouldEqual("outer");
    [Fact] void should_dispatch_the_inner_event_under_the_outer_subject() => _subjectSeenBy["inner-event"].ShouldEqual("outer");
    [Fact] void should_dispatch_the_inner_subject() => _commandResponseValueHandlers.Received(1).Handle(Arg.Any<CommandContext>(), _innerSubject);
    [Fact] void should_not_update_the_context_for_the_inner_subject() => _commandResponseValueHandlers.DidNotReceive().UpdateContext(Arg.Any<CommandContext>(), _innerSubject);
    [Fact] void should_return_the_receipt_as_the_response() => _result.ResponseValue.ShouldEqual(_receipt);

    public record Subject(string Name);
    public record Event(string Name);
    public record Receipt(string Number);

    void EstablishHandlers()
    {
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
        _commandResponseValueHandlers.Handle(Arg.Any<CommandContext>(), Arg.Any<object>())
            .Returns(call =>
            {
                if (call[1] is Event @event)
                {
                    _subjectSeenBy[@event.Name] = (string)((CommandContext)call[0]).Values["subject"];
                }

                return CommandResult.Success(_correlationId);
            });
    }
}
