// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_exceeds_its_budget : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
        _log.WaitForAfterCommitCancellationOn = "A";
        _services.Configure<CommandOperationOptions>(options => options.AfterCommitTimeout = TimeSpan.FromMilliseconds(100));
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A"), new given.AfterCommitOperation("B")]));

    [Fact] void should_report_the_cooperative_call_past_its_budget_as_expired() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.BudgetExpired);
    [Fact] void should_not_start_another_call_after_the_deadline() => _result.OperationOutcomes[1].AfterCommit.ShouldEqual(CommandOperationAfterCommit.BudgetExpired);
    [Fact] void should_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeTrue();
    [Fact] void should_keep_the_committed_outcome() => _result.IsSuccess.ShouldBeTrue();
}
