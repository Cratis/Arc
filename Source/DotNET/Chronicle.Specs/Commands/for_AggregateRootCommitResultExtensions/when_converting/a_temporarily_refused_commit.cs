// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Aggregates;
using Cratis.Arc.Commands;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Arc.Chronicle.Commands.for_AggregateRootCommitResultExtensions.when_converting;

public class a_temporarily_refused_commit : given.all_dependencies
{
    CommandResult _result;
    CommandResult _withValidationError;

    void Because()
    {
        var refused = new AggregateRootCommitResult
        {
            Errors = [new AppendError("ConstraintIndexUnavailable")],
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2)
        };
        _result = refused.ToCommandResult(_correlationId);
        _withValidationError = new AggregateRootCommitResult
        {
            Errors = [new AppendError("ConstraintIndexUnavailable")],
            IsRetryable = true,
            RetryAfter = TimeSpan.FromSeconds(2),
            ValidationResults = [Validation.ValidationResult.Error("rejected", [])]
        }.ToCommandResult(_correlationId);
    }

    [Fact] void should_fail() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_keep_the_retry_outcome() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_keep_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(2));
    [Fact] void should_report_service_unavailable() => Http.EndpointRouteHelper.GetStatusCode(_result).ShouldEqual(System.Net.HttpStatusCode.ServiceUnavailable);
    [Fact] void should_not_be_retryable_when_a_validation_error_accompanies_it() => _withValidationError.IsRetryable.ShouldBeFalse();
}
