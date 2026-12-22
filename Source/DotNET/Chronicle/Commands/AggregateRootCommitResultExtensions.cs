// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Chronicle.Aggregates;
using Cratis.Arc.Validation;
using Cratis.Execution;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Extension methods for converting <see cref="AggregateRootCommitResult"/> to command results.
/// </summary>
public static class AggregateRootCommitResultExtensions
{
    /// <summary>
    /// Converts an <see cref="AggregateRootCommitResult"/> to a <see cref="Arc.Commands.CommandResult"/>,
    /// mapping constraint violations, concurrency violations, append errors, and aggregate-reported
    /// validation results into the returned <see cref="Arc.Commands.CommandResult"/>. A commit refused temporarily
    /// (<see cref="AggregateRootCommitResult.IsRetryable"/>) keeps its retry outcome and delay, unless a violation or
    /// validation error accompanies it.
    /// </summary>
    /// <param name="result">The <see cref="AggregateRootCommitResult"/> to convert.</param>
    /// <param name="correlationId">The <see cref="Cratis.Execution.CorrelationId"/> to assign to the result.</param>
    /// <returns>A <see cref="Arc.Commands.CommandResult"/> representing the outcome.</returns>
    public static Arc.Commands.CommandResult ToCommandResult(this AggregateRootCommitResult result, CorrelationId correlationId)
    {
        var validationResults = new List<ValidationResult>(result.ValidationResults);

        if (result.ConstraintViolations.Any())
        {
            validationResults.AddRange(result.ConstraintViolations.Select(v => v.ToValidationResult()));
        }

        if (result.ConcurrencyViolations.Any())
        {
            validationResults.AddRange(result.ConcurrencyViolations.Select(violation => result.FreshIdentifiers?.Owns(violation) == true
                ? GeneratedIdentifierCollision.CreateValidationResult(violation)
                : violation.ToValidationResult()));
        }

        // A temporary refusal is only retryable while nothing permanent accompanies it: a violation or a validation error
        // cannot be resolved by sending the same command again.
        var isRetryable = result.IsRetryable
            && result.Errors.Any()
            && !result.ConstraintViolations.Any()
            && !result.ConcurrencyViolations.Any()
            && !validationResults.Exists(validation => validation.Severity == ValidationResultSeverity.Error);

        return new Arc.Commands.CommandResult
        {
            CorrelationId = correlationId,
            IsRetryable = isRetryable,
            RetryAfter = isRetryable ? result.RetryAfter : null,
            ValidationResults = validationResults,
            ExceptionMessages = result.Errors.Any() ? result.Errors.Select(e => e.Value) : []
        };
    }
}
