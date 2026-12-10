// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_an_operation_declares_no_after_commit : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.NamedOperation("A")]));

    [Fact] void should_report_not_declared() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.NotDeclared);
    [Fact] void should_behave_as_before() => _log.Calls.ShouldEqual(["execute:A"]);
    [Fact] void should_not_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeFalse();
    [Fact] void should_not_set_up_the_context_again_after_commit() => _commandContextModifier.Received(1).SetCurrent(Arg.Any<CommandContext>());
    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
}
