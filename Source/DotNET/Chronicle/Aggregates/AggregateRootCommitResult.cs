// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Chronicle.Commands;
using Cratis.Arc.Validation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Transactions;

namespace Cratis.Arc.Chronicle.Aggregates;

/// <summary>
/// Represents the result of committing an <see cref="IAggregateRoot"/>.
/// </summary>
public class AggregateRootCommitResult
{
    /// <summary>
    /// Gets list of committed events ordered by their sequence number.
    /// </summary>
    public IEnumerable<object> Events { get; init; } = [];

    /// <summary>
    /// Gets the sequence numbers assigned to each committed event, in the same order as <see cref="Events"/>.
    /// </summary>
    public IEnumerable<EventSequenceNumber> SequenceNumbers { get; init; } = [];

    /// <summary>
    /// Gets the constraint violations that occurred during the commit.
    /// </summary>
    public IEnumerable<ConstraintViolation> ConstraintViolations { get; init; } = [];

    /// <summary>
    /// Gets the concurrency violations that occurred during the commit.
    /// </summary>
    public IEnumerable<ConcurrencyViolation> ConcurrencyViolations { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the commit was successful.
    /// </summary>
    public bool IsSuccess =>
        !ConstraintViolations.Any() &&
        !ConcurrencyViolations.Any() &&
        !Errors.Any() &&
        !ValidationResults.Any(v => v.Severity == ValidationResultSeverity.Error);

    /// <summary>
    /// Gets any exception messages that might have occurred.
    /// </summary>
    public IEnumerable<AppendError> Errors { get; init; } = [];

    /// <summary>
    /// Gets the validation results reported by the aggregate root during processing.
    /// </summary>
    public IEnumerable<ValidationResult> ValidationResults { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the commit was refused temporarily without writing its events, so the same command can succeed when retried.
    /// </summary>
    /// <remarks>
    /// Only meaningful for an unsuccessful commit that carries no violations or validation errors; those are permanent
    /// and take precedence when converting to a command result. Defaults to false.
    /// </remarks>
    public bool IsRetryable { get; init; }

    /// <summary>
    /// Gets the kernel's suggested delay before retrying, otherwise null. Only meaningful when <see cref="IsRetryable"/> is true.
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>
    /// Gets generated-target provenance from the unit that produced this result.
    /// </summary>
    internal FreshIdentifierProvenance? FreshIdentifiers { get; init; }

    /// <summary>
    /// Implicitly convert from <see cref="AggregateRootCommitResult"/> to <see cref="bool"/>.
    /// </summary>
    /// <param name="result">The <see cref="AggregateRootCommitResult"/>.</param>
    public static implicit operator bool(AggregateRootCommitResult result) => result.IsSuccess;

    /// <summary>
    /// Create a successful <see cref="AggregateRootCommitResult"/>.
    /// </summary>
    /// <param name="events">Collection of events.</param>
    /// <param name="sequenceNumbers">Optional collection of <see cref="EventSequenceNumber"/> assigned to each event.</param>
    /// <param name="validationResults">Optional collection of <see cref="ValidationResult"/> reported during processing.</param>
    /// <returns><see cref="AggregateRootCommitResult"/>.</returns>
    public static AggregateRootCommitResult Successful(
        IImmutableList<object>? events = default,
        IEnumerable<EventSequenceNumber>? sequenceNumbers = default,
        IEnumerable<ValidationResult>? validationResults = default) =>
        new()
        {
            Events = events ?? ImmutableList<object>.Empty,
            SequenceNumbers = sequenceNumbers ?? [],
            ValidationResults = validationResults ?? []
        };

    /// <summary>
    /// Create an <see cref="AggregateRootCommitResult"/> representing a failed commit due to validation errors.
    /// </summary>
    /// <param name="validationResults">The <see cref="ValidationResult"/> instances that caused the failure.</param>
    /// <returns>A new failed <see cref="AggregateRootCommitResult"/>.</returns>
    public static AggregateRootCommitResult WithErrors(IEnumerable<ValidationResult> validationResults) =>
        new()
        {
            ValidationResults = validationResults.ToArray()
        };

    /// <summary>
    /// Create an <see cref="AggregateRootCommitResult"/> from <see cref="IUnitOfWork"/>.
    /// </summary>
    /// <param name="unitOfWork"><see cref="IUnitOfWork"/> to create from.</param>
    /// <param name="sequenceNumbers">The <see cref="EventSequenceNumber"/> values assigned to each committed event, in order.</param>
    /// <param name="validationResults">Optional collection of <see cref="ValidationResult"/> reported during processing.</param>
    /// <returns>A new instance of <see cref="AggregateRootCommitResult"/>.</returns>
    public static AggregateRootCommitResult CreateFrom(
        IUnitOfWork unitOfWork,
        IEnumerable<EventSequenceNumber> sequenceNumbers,
        IEnumerable<ValidationResult>? validationResults = default) =>
        CreateFrom(unitOfWork, unitOfWork.GetEvents(), sequenceNumbers, validationResults);

    /// <summary>
    /// Create an <see cref="AggregateRootCommitResult"/> for a specific set of committed events.
    /// </summary>
    /// <param name="unitOfWork"><see cref="IUnitOfWork"/> to take violations and errors from.</param>
    /// <param name="events">The committed events to report, corresponding one-to-one with <paramref name="sequenceNumbers"/>.</param>
    /// <param name="sequenceNumbers">The <see cref="EventSequenceNumber"/> values assigned to each committed event, in order.</param>
    /// <param name="validationResults">Optional collection of <see cref="ValidationResult"/> reported during processing.</param>
    /// <returns>A new instance of <see cref="AggregateRootCommitResult"/>.</returns>
    public static AggregateRootCommitResult CreateFrom(
        IUnitOfWork unitOfWork,
        IEnumerable<object> events,
        IEnumerable<EventSequenceNumber> sequenceNumbers,
        IEnumerable<ValidationResult>? validationResults = default) =>
        new()
        {
            FreshIdentifiers = FreshIdentifierScopes.For(unitOfWork),
            Events = events.ToArray(),
            SequenceNumbers = sequenceNumbers.ToArray(),
            ConstraintViolations = unitOfWork.GetConstraintViolations().ToArray(),
            ConcurrencyViolations = unitOfWork.GetConcurrencyViolations().ToArray(),
            Errors = unitOfWork.GetAppendErrors().ToArray(),
            ValidationResults = validationResults ?? []
        };
}
