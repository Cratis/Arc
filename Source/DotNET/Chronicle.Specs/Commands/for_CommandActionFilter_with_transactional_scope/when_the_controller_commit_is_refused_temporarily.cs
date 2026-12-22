// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Commands.for_CommandActionFilter_with_transactional_scope;

public class when_the_controller_commit_is_refused_temporarily : given.a_controller_invoking_the_pipeline
{
    void Establish()
    {
        RefuseTheControllerCommitTemporarily();
        _action = () =>
        {
            Stage("controller");
            return Task.CompletedTask;
        };
    }

    Task Because() => Invoke();

    [Fact] void should_fail_the_controller_command() => ControllerResult.IsSuccess.ShouldBeFalse();
    [Fact] void should_invite_a_retry_because_nothing_was_written() => ControllerResult.IsRetryable.ShouldBeTrue();
    [Fact] void should_carry_the_retry_delay() => ControllerResult.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
}
