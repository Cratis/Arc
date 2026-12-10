// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_the_commit_succeeds_with_after_commit : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A"), new given.AfterCommitOperation("B")]));

    [Fact] void should_run_after_commit_in_forward_order_after_execution() => _log.Calls.ShouldEqual(["execute:A", "execute:B", "after:A", "after:B"]);
    [Fact] void should_report_completion() => _result.OperationOutcomes.Select(outcome => outcome.AfterCommit).ShouldEqual([CommandOperationAfterCommit.Completed, CommandOperationAfterCommit.Completed]);
    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeFalse();
}
