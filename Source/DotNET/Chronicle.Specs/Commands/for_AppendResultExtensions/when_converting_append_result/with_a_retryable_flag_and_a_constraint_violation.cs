// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_AppendResultExtensions.when_converting_append_result;

public class with_a_retryable_flag_and_a_constraint_violation : given.all_dependencies
{
    AppendResult _appendResult;
    CommandResult _result;

    void Establish()
    {
        var violation = new ConstraintViolation(
            EventTypeId.Unknown,
            EventSequenceNumber.Unavailable,
            ConstraintType.Unknown,
            new ConstraintName("TestConstraint"),
            new ConstraintViolationMessage("Test violation message"),
            new ConstraintViolationDetails());

        _appendResult = AppendResult.Failed(_correlationId, [violation]) with { IsRetryable = true, RetryAfter = TimeSpan.FromSeconds(1) };
    }

    void Because() => _result = _appendResult.ToCommandResult();

    [Fact] void should_return_failed_command_result() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_be_retryable() => _result.IsRetryable.ShouldBeFalse();
    [Fact] void should_have_the_violation() => _result.ValidationResults.Count().ShouldEqual(1);
    [Fact] void should_not_carry_a_retry_delay() => _result.RetryAfter.ShouldBeNull();
}
