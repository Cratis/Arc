// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;
using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_recovering_operations;

public class and_an_immediate_append_was_refused_temporarily : given.a_command_declaring_operations
{
    void Establish() => _operations.OnExecute = _ => _appends.OnNext([new(null!, AppendResult.Failed(Correlation, [new AppendError("ConstraintIndexUnavailable")]) with
    {
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(2)
    })]);

    async Task Because() => _result = await ExecuteOperations(new RecordedOperation("A"));

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_compensate_the_executed_operation_because_nothing_was_written() => _operations.Calls.ShouldEqual(["execute:A", "compensate:A"]);
    [Fact] void should_report_completed_recovery() => _result.Recovery.Status.ShouldEqual(CommandRecoveryStatus.Completed);
}
