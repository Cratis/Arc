// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_calls_together_exceed_the_shared_budget : given.an_operation_pipeline
{
    FakeTimeProvider _time;

    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];
        _time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        _services.AddSingleton(new CommandOperationBudgetClock(_time));
        _services.Configure<CommandOperationOptions>(options => options.AfterCommitTimeout = TimeSpan.FromSeconds(10));
        _log.AfterCommitClock = _time;
        _log.AfterCommitDuration = TimeSpan.FromSeconds(6);
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A"), new given.AfterCommitOperation("B"), new given.AfterCommitOperation("C")]));

    [Fact] void should_complete_the_call_that_ends_within_the_shared_budget() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Completed);
    [Fact] void should_report_the_call_that_crosses_the_shared_deadline_as_expired() => _result.OperationOutcomes[1].AfterCommit.ShouldEqual(CommandOperationAfterCommit.BudgetExpired);
    [Fact] void should_not_start_a_call_after_the_shared_deadline() => _log.Calls.ShouldEqual(["execute:A", "execute:B", "execute:C", "after:A", "after:B"]);
    [Fact] void should_report_the_call_not_started_as_expired() => _result.OperationOutcomes[2].AfterCommit.ShouldEqual(CommandOperationAfterCommit.BudgetExpired);
    [Fact] void should_report_post_commit_failures() => _result.HasPostCommitOperationFailures.ShouldBeTrue();
    [Fact] void should_keep_the_committed_outcome() => _result.IsSuccess.ShouldBeTrue();
}
