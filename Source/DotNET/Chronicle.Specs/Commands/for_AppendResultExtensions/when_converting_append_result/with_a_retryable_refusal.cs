// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_AppendResultExtensions.when_converting_append_result;

public class with_a_retryable_refusal : given.all_dependencies
{
    AppendResult _appendResult;
    CommandResult _result;

    void Establish() => _appendResult = AppendResult.Failed(_correlationId, [new AppendError("ConstraintIndexUnavailable")]) with
    {
        IsRetryable = true,
        RetryAfter = TimeSpan.FromSeconds(1)
    };

    void Because() => _result = _appendResult.ToCommandResult();

    [Fact] void should_return_failed_command_result() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_be_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_stay_authorized() => _result.IsAuthorized.ShouldBeTrue();
    [Fact] void should_include_the_refusal() => _result.ExceptionMessages.ShouldContainOnly("ConstraintIndexUnavailable");
    [Fact] void should_carry_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(1));
}
