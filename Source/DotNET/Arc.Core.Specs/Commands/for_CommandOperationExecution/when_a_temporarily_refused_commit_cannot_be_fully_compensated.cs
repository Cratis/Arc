// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_a_temporarily_refused_commit_cannot_be_fully_compensated : given.an_operation_pipeline
{
    void Establish()
    {
        _log.FailCompensationOn = "A";
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted);
        participant.Complete(Arg.Any<CommandContext>(), Arg.Any<CommandResult>()).Returns(call =>
        {
            ((CommandResult)call[1]).MergeWith(CommandResult.Retryable(_correlationId, "temporarily refused"));
            return Task.CompletedTask;
        });
        _scopes = [participant];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.NamedOperation("A")]));

    [Fact] void should_report_incomplete_recovery() => _result.Recovery.Status.ShouldEqual(CommandRecoveryStatus.Incomplete);
    [Fact] void should_not_be_retryable_because_a_retry_would_repeat_the_operation() => _result.IsRetryable.ShouldBeFalse();
}
