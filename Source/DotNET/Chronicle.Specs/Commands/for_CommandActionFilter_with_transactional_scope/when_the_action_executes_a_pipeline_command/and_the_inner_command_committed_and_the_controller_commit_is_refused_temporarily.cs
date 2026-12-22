// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Commands.for_CommandActionFilter_with_transactional_scope.when_the_action_executes_a_pipeline_command;

public class and_the_inner_command_committed_and_the_controller_commit_is_refused_temporarily : given.a_controller_invoking_the_pipeline
{
    void Establish()
    {
        RefuseTheControllerCommitTemporarily();
        _action = async () =>
        {
            Stage("controller");
            _innerResult = await Execute(new OffCommand());
        };
    }

    Task Because() => Invoke();

    [Fact] void should_have_committed_the_inner_command() => _committed.ShouldEqual(["inner"]);
    [Fact] void should_fail_the_controller_command() => ControllerResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_invite_a_retry_that_would_repeat_the_inner_commit() => ControllerResult.IsRetryable.ShouldBeFalse();
}
