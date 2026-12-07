// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Arc.Authorization;
using Cratis.Arc.Availability;
using Cratis.Arc.Contexts;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Validation;
using Cratis.Execution;

namespace Cratis.Arc.Queries;

/// <summary>
/// Represents the result coming from performing a query.
/// </summary>
public partial class QueryResult
{
    /// <summary>
    /// Gets or inits the <see cref="PagingInfo"/> for the query.
    /// </summary>
    public PagingInfo Paging { get; set; } = PagingInfo.NotPaged;

    /// <summary>
    /// Gets the <see cref="CorrelationId"/> associated with the command.
    /// </summary>
    public CorrelationId CorrelationId { get; set; } = new(Guid.Empty);

    /// <summary>
    /// The data returned.
    /// </summary>
    public object Data { get; set; } = default!;

    /// <summary>
    /// Gets whether or not the query executed successfully.
    /// </summary>
    public bool IsSuccess => IsReady && IsAuthorized && IsValid && !HasExceptions;

    /// <summary>
    /// Gets whether the query result is ready.
    /// </summary>
    /// <remarks>
    /// An observable query that has not yet produced its first result is not ready. This is a transient state, distinct
    /// from a failure: <see cref="HasExceptions"/> stays false so a caller does not mistake "not produced yet" for a
    /// crash. The HTTP layer surfaces it as <c>202 Accepted</c> rather than an error status.
    /// </remarks>
    public bool IsReady { get; set; } = true;

    /// <summary>
    /// Gets a hint telling an HTTP caller how to obtain the first result when <see cref="IsReady"/> is false.
    /// </summary>
    /// <remarks>
    /// Set only on the <c>202 Accepted</c> not-ready response of an observable query requested over plain HTTP. It names
    /// the query-string key that makes the request wait for the first result. Omitted from the JSON when not set.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NotReadyHint { get; internal set; }

    /// <summary>
    /// Gets whether the query was authorized to execute.
    /// </summary>
    public bool IsAuthorized { get; set; } = true;

    /// <summary>
    /// Gets or sets the reason for authorization failure, if any.
    /// </summary>
    /// <remarks>
    /// <see cref="Availability.AvailabilityReason.NotAvailable"/> tells a part that is not available apart from one the
    /// caller is not allowed to use.
    /// </remarks>
    public string AuthorizationFailureReason { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the failure is temporary and the same request can succeed when retried.
    /// </summary>
    /// <remarks>
    /// A retryable result is an error, never a denial: <see cref="IsAuthorized"/> stays true. It is reported over HTTP as
    /// 503 Service Unavailable.
    /// </remarks>
    public bool IsRetryable { get; set; }

    /// <summary>
    /// Gets the stable public code for a mapped exception, if any.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ErrorCode { get; internal set; }

    /// <summary>
    /// Gets explicitly authored catalog feedback for the mapped exception, when it determines the outcome.
    /// </summary>
    [JsonPropertyName("feedback")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PublicFailureFeedback? Feedback
    {
        get => field is not null && HasExceptions && IsAuthorized && IsValid && !IsRetryable && IsReady ? field : null;
        internal set;
    }

    /// <summary>
    /// Gets whether the query is valid.
    /// </summary>
    public bool IsValid => !ValidationResults.Any();

    /// <summary>
    /// Gets whether there are any exceptions that occurred.
    /// </summary>
    public bool HasExceptions => ExceptionMessages.Any();

    /// <summary>
    /// Gets the validation results for the query.
    /// </summary>
    public IEnumerable<ValidationResult> ValidationResults { get; set; } = [];

    /// <summary>
    /// Gets any exception messages that might have occurred.
    /// </summary>
    public IEnumerable<string> ExceptionMessages { get; set; } = [];

    /// <summary>
    /// Gets the stack trace if there was an exception.
    /// </summary>
    public string ExceptionStackTrace { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional change set describing what changed since the previous update.
    /// </summary>
    /// <remarks>
    /// When set, the client may use this to apply delta updates to its local state instead of
    /// replacing the full dataset. When <see langword="null"/>, the client must treat <see cref="Data"/>
    /// as the complete current snapshot.
    /// </remarks>
    public ChangeSet? ChangeSet { get; set; }

    /// <summary>Gets or sets the server-only first exception and its response mapping.</summary>
    internal ExceptionResponseCandidate? ExceptionResponseCandidate { get; set; }

    /// <summary>
    /// Represents a successful command result.
    /// </summary>
    /// <param name="correlationId">The correlation ID.</param>
    /// <returns>A successful <see cref="QueryResult"/>.</returns>
    public static QueryResult Success(CorrelationId correlationId) => new() { CorrelationId = correlationId };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing an unauthorized query execution.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    /// <remarks>
    /// Kept as a separate overload, not as an optional parameter on <see cref="Unauthorized(CorrelationId, string?)"/>,
    /// so that assemblies compiled against earlier versions keep binding to this exact signature.
    /// </remarks>
    public static QueryResult Unauthorized(CorrelationId correlationId) => Unauthorized(correlationId, null);

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing an unauthorized query execution with a reason.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="reason">Optional reason for the authorization failure.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult Unauthorized(CorrelationId correlationId, string? reason) => new() { CorrelationId = correlationId, IsAuthorized = false, AuthorizationFailureReason = reason ?? string.Empty };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing a temporary failure that can succeed when retried.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="message">The message describing the failure.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult Retryable(CorrelationId correlationId, string message) => new() { CorrelationId = correlationId, IsRetryable = true, ExceptionMessages = [message] };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing an observable query that has not yet produced its first result.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <returns>A <see cref="QueryResult"/> that is not ready and carries no exception.</returns>
    /// <remarks>
    /// Use this instead of an error result for the transient "no first result yet" state: it keeps
    /// <see cref="HasExceptions"/> false so a caller does not read a pending observable query as a crash.
    /// </remarks>
    public static QueryResult NotReady(CorrelationId correlationId) => new() { CorrelationId = correlationId, IsReady = false };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing a missing performer.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="name">The name of the query that is missing a performer.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult MissingPerformer(CorrelationId correlationId, FullyQualifiedQueryName name) => new() { CorrelationId = correlationId, ExceptionMessages = [$"No performer found for query {name}"] };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing a validation error for a specific field.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="memberName">The name of the field that failed validation.</param>
    /// <param name="message">The validation error message.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult WithValidationError(CorrelationId correlationId, string memberName, string message) =>
        new()
        {
            CorrelationId = correlationId,
            ValidationResults = [ValidationResult.Error(message, [memberName])]
        };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing an error.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="message">The error message.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult Error(CorrelationId correlationId, string message) => new() { CorrelationId = correlationId, ExceptionMessages = [message] };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> representing an error.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="exception">The exception.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    public static QueryResult Error(CorrelationId correlationId, Exception exception) =>
        UnauthorizedCause.IsCauseOf(exception)
            ? Unauthorized(correlationId)
            : exception is AvailabilityNotDecidedException or ContextValueUnavailableException
                ? Retryable(correlationId, exception.Message)
                : new() { CorrelationId = correlationId, ExceptionMessages = [exception.Message], ExceptionStackTrace = exception.StackTrace ?? string.Empty, ExceptionResponseCandidate = exception is IValidationFailure ? null : new(exception) };

    /// <summary>
    /// Creates a new <see cref="QueryResult"/> from an exception.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the query.</param>
    /// <param name="exception">The exception to convert.</param>
    /// <returns>A <see cref="QueryResult"/>.</returns>
    /// <remarks>
    /// An exception implementing <see cref="IValidationFailure"/> represents invalid client input and becomes a
    /// validation failure (mapping to HTTP 400); any other exception becomes an error result (HTTP 500). This lets
    /// code running inside the pipeline reject a query as invalid without knowing how the result is serialized.
    /// </remarks>
    public static QueryResult FromException(CorrelationId correlationId, Exception exception) =>
        UnauthorizedCause.IsCauseOf(exception)
            ? Unauthorized(correlationId)
            : exception is IValidationFailure validationFailure
                ? new() { CorrelationId = correlationId, ValidationResults = [validationFailure.ValidationResult] }
                : Error(correlationId, exception);

    /// <summary>
    /// Merges the results of one or more <see cref="QueryResult"/> instances into this.
    /// </summary>
    /// <param name="queryResults">Params of <see cref="QueryResult"/> to merge with.</param>
    public void MergeWith(params QueryResult[] queryResults)
    {
        IsReady = IsReady && queryResults.All(r => r.IsReady);
        IsAuthorized = IsAuthorized && queryResults.All(r => r.IsAuthorized);
        IsRetryable |= queryResults.Any(r => r.IsRetryable);
        if (string.IsNullOrEmpty(AuthorizationFailureReason))
        {
            AuthorizationFailureReason = queryResults.Select(r => r.AuthorizationFailureReason).FirstOrDefault(reason => !string.IsNullOrEmpty(reason)) ?? string.Empty;
        }

        ValidationResults = [.. ValidationResults, .. queryResults.SelectMany(r => r.ValidationResults)];
        if (!HasExceptions)
        {
            var firstFailure = queryResults.FirstOrDefault(result => result.HasExceptions);
            ExceptionResponseCandidate = firstFailure?.ExceptionResponseCandidate;
            ErrorCode = firstFailure?.ErrorCode;
            Feedback = firstFailure?.Feedback;
        }
        ExceptionMessages = [.. ExceptionMessages, .. queryResults.SelectMany(r => r.ExceptionMessages)];
        ExceptionStackTrace = string.Join(Environment.NewLine, new[] { ExceptionStackTrace }.Concat(queryResults.Select(r => r.ExceptionStackTrace)));
        Data = queryResults.Select(r => r.Data).FirstOrDefault() ?? Data;
        if (ExceptionStackTrace.StartsWith(Environment.NewLine))
        {
            ExceptionStackTrace = ExceptionStackTrace[Environment.NewLine.Length..];
        }
    }
}
