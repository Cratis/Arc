// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_after_commit_requests_failure_context : given.an_operation_pipeline
{
    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A"), new FailureContextAfterCommit()]));

    [Fact] void should_reject_before_any_execution() => _log.Calls.ShouldBeEmpty();
    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_report_a_diagnostic() => _result.ExceptionMessages.Single().ShouldContain("AfterCommit");

    public record FailureContextAfterCommit : ICommandOperation
    {
        public void Execute() { }
        public void AfterCommit(CommandOperationFailure failure) { }
    }
}
