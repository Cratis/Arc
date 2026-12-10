// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_is_not_reached_because_commit_is_rejected : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted);
        participant.Complete(Arg.Any<CommandContext>(), Arg.Any<CommandResult>()).Returns(call =>
        {
            ((CommandResult)call[1]).MergeWith(CommandResult.Error(_correlationId, "commit rejected"));
            return Task.CompletedTask;
        });
        _scopes = [participant];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A")]));

    [Fact] void should_not_run_after_commit() => _log.Calls.Exists(call => call.StartsWith("after:")).ShouldBeFalse();
    [Fact] void should_report_skipped() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Skipped);
    [Fact] void should_compensate_instead() => _log.Calls.ShouldEqual(["execute:A", "compensate:A"]);
}
