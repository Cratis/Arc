// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Testing.Commands.for_CommandScenario.operations;

public class when_executing_after_commit_operations : Specification
{
    CommandScenario<given.ConfirmReservationCommand> _scenario;
    given.ICapacityReservations _reservations;
    Guid _key;
    CommandResult _result;

    void Establish()
    {
        _key = Guid.NewGuid();
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        _reservations = Substitute.For<given.ICapacityReservations>();
        _scenario = new();
        _scenario.Services.AddSingleton(_reservations);
        _scenario.Services.AddSingleton<IInstancesOf<ICommandExecutionScope>>(new KnownInstancesOf<ICommandExecutionScope>([participant]));
    }

    async Task Because() => _result = await _scenario.Execute(new(_key));
    async Task Destroy() => await _scenario.DisposeAsync();

    [Fact] void should_succeed() => _result.ShouldBeSuccessful();
    [Fact] void should_run_the_real_after_commit() => _reservations.Received(1).Reserve(_key, "confirmed", 1, Arg.Any<CancellationToken>());
    [Fact] void should_assert_completion_on_the_scenario() => _scenario.ShouldHaveCompletedAfterCommit<given.ConfirmReservation>();
    [Fact] void should_assert_completion_on_the_result() => _result.ShouldHaveCompletedAfterCommit<given.ConfirmReservation>();
    [Fact] void should_assert_failure_on_the_scenario() => _scenario.ShouldHaveFailedAfterCommit<given.FailingConfirmation>();
    [Fact] void should_assert_failure_on_the_result() => _result.ShouldHaveFailedAfterCommit<given.FailingConfirmation>();
    [Fact] void should_not_claim_completion_for_a_failed_after_commit() => Catch.Exception(_scenario.ShouldHaveCompletedAfterCommit<given.FailingConfirmation>).ShouldBeOfExactType<CommandResultAssertionException>();
    [Fact] void should_not_claim_failure_for_a_completed_after_commit() => Catch.Exception(_scenario.ShouldHaveFailedAfterCommit<given.ConfirmReservation>).ShouldBeOfExactType<CommandResultAssertionException>();
}
