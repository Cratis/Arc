// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Validation;
using Cratis.Execution;

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_merging_a_permanent_failure_with_a_temporary_refusal : Specification
{
    CommandResult[] _refusalFirst;
    CommandResult[] _failureFirst;
    string[] _failures;

    void Establish() => _failures = ["validation", "exception", "unauthorized"];

    void Because()
    {
        _refusalFirst = [.. _failures.Select(kind => Merge(Refusal(), Failure(kind)))];
        _failureFirst = [.. _failures.Select(kind => Merge(Failure(kind), Refusal()))];
    }

    [Fact] void should_not_be_retryable_when_the_refusal_is_merged_first() => _refusalFirst.Any(result => result.IsRetryable).ShouldBeFalse();
    [Fact] void should_not_be_retryable_when_the_failure_is_merged_first() => _failureFirst.Any(result => result.IsRetryable).ShouldBeFalse();
    [Fact] void should_drop_the_retry_delay_when_the_refusal_is_merged_first() => _refusalFirst.Any(result => result.RetryAfter is not null).ShouldBeFalse();
    [Fact] void should_drop_the_retry_delay_when_the_failure_is_merged_first() => _failureFirst.Any(result => result.RetryAfter is not null).ShouldBeFalse();

    static CommandResult Refusal() => CommandResult.Retryable(CorrelationId.New(), "Please retry", TimeSpan.FromSeconds(3));

    static CommandResult Failure(string kind) => kind switch
    {
        "validation" => new CommandResult { ValidationResults = [ValidationResult.Error("invalid")] },
        "exception" => CommandResult.Error(CorrelationId.New(), "failed"),
        _ => CommandResult.Unauthorized(CorrelationId.New())
    };

    static CommandResult Merge(CommandResult target, CommandResult other)
    {
        target.MergeWith(other);
        return target;
    }
}
