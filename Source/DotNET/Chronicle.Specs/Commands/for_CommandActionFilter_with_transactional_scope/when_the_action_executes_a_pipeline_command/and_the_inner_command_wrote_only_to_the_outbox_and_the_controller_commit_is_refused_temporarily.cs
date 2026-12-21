// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_CommandActionFilter_with_transactional_scope.when_the_action_executes_a_pipeline_command;

public class and_the_inner_command_wrote_only_to_the_outbox_and_the_controller_commit_is_refused_temporarily : given.a_controller_invoking_the_pipeline
{
    void Establish()
    {
        RefuseTheControllerCommitTemporarily();
        _handle = _ =>
        {
            _outboxAppends.OnNext([new(null!, AppendResult.Success(Correlation, new EventSequenceNumber(7)))]);
            return Task.FromResult<object?>(null);
        };
        _action = async () =>
        {
            Stage("controller");
            _innerResult = await Execute(new OffCommand());
        };
    }

    Task Because() => Invoke();

    [Fact] void should_succeed_the_inner_command() => _innerResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_inner_outbox_write_as_committed() => _scope.GetCommitDisposition(_context).ShouldEqual(CommandCommitDisposition.Committed);
    [Fact] void should_not_commit_to_the_log() => _committed.ShouldBeEmpty();
    [Fact] void should_fail_the_controller_command() => ControllerResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_invite_a_retry_that_would_repeat_the_outbox_write() => ControllerResult.IsRetryable.ShouldBeFalse();
}
