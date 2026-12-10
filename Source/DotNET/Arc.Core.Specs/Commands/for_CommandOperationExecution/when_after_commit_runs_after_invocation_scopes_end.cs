// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_runs_after_invocation_scopes_end : given.an_operation_pipeline
{
    void Establish()
    {
        var participant = Substitute.For<ICommandOperationExecutionScope>();
        participant.IsCommitParticipant.Returns(true);
        participant.GetCommitDisposition(Arg.Any<CommandContext>()).Returns(CommandCommitDisposition.NotCommitted, CommandCommitDisposition.Committed);
        var invocationScope = Substitute.For<ICommandOperationExecutionScope, ICommandInvocationExecutionScope>();
        ((ICommandInvocationExecutionScope)invocationScope).When(scope => scope.End(Arg.Any<CommandContext>())).Do(_ => _log.Calls.Add("end"));
        _scopes = [invocationScope, participant];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A")]));

    [Fact] void should_end_invocation_scopes_before_after_commit() => _log.Calls.ShouldEqual(["execute:A", "end", "after:A"]);
}
