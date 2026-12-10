// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_an_after_commit_fails : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
        _log.FailAfterCommitOn = "A";
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A"), new given.AfterCommitOperation("B")]));

    [Fact] void should_continue_with_the_next_after_commit() => _log.Calls.ShouldEqual(["execute:A", "execute:B", "after:A", "after:B"]);
    [Fact] void should_keep_the_committed_outcome() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_report_command_exceptions() => _result.ExceptionMessages.ShouldBeEmpty();
    [Fact] void should_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeTrue();
    [Fact] void should_mark_the_failing_outcome() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Failed);
    [Fact] void should_mark_the_other_outcome_completed() => _result.OperationOutcomes[1].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Completed);
    [Fact] void should_not_compensate() => _log.Calls.Exists(call => call.StartsWith("compensate")).ShouldBeFalse();
    [Fact] void should_not_need_recovery() => _result.Recovery.Status.ShouldEqual(CommandRecoveryStatus.NotNeeded);
}
