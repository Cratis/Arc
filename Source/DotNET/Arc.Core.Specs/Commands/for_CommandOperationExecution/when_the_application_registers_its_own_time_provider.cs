// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_the_application_registers_its_own_time_provider : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _scopes = [participant];

        // A clock that never advances must not stall the post-commit budget of a committed command.
        _services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        _log.WaitForAfterCommitCancellationOn = "A";
        _services.Configure<CommandOperationOptions>(options => options.AfterCommitTimeout = TimeSpan.FromMilliseconds(100));
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A")]));

    [Fact] void should_still_expire_the_budget_on_the_system_clock() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.BudgetExpired);
    [Fact] void should_keep_the_committed_outcome() => _result.IsSuccess.ShouldBeTrue();
}
