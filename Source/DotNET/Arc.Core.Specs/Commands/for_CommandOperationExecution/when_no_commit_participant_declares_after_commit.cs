// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandOperationExecution;

public class when_no_commit_participant_declares_after_commit : given.an_operation_pipeline
{
    void Establish()
    {
        _scopes = [];
    }

    async Task Because() => _result = await Run(new given.OperationCommand([new given.AfterCommitOperation("A")]));

    [Fact] void should_not_run_after_commit() => _log.Calls.Exists(call => call.StartsWith("after:")).ShouldBeFalse();
    [Fact] void should_report_skipped() => _result.OperationOutcomes[0].AfterCommit.ShouldEqual(CommandOperationAfterCommit.Skipped);
}
