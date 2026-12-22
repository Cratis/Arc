// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;
using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.when_recovering_operations;

public class and_an_outbox_append_committed_before_the_command_failed : given.a_command_declaring_operations
{
    void Establish()
    {
        _operations.OnExecute = name =>
        {
            if (name == "A")
            {
                _outboxAppends.OnNext([new(null!, AppendResult.Success(Correlation, new EventSequenceNumber(7)))]);
            }
        };
        _operations.FailOn = "B";
    }

    async Task Because() => _result = await ExecuteOperations(new RecordedOperation("A"), new RecordedOperation("B"));

    [Fact] void should_fail_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_compensate_operations_over_a_write_that_committed() => _operations.Calls.ShouldEqual(["execute:A", "execute:B"]);
    [Fact] void should_report_suppressed_recovery() => _result.Recovery.Status.ShouldEqual(CommandRecoveryStatus.Suppressed);
}
