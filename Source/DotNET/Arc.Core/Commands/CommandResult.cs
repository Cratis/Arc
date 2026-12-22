// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Arc.Authorization;
using Cratis.Arc.Availability;
using Cratis.Arc.Contexts;
using Cratis.Arc.Exceptions;
using Cratis.Arc.Validation;
using Cratis.Execution;

namespace Cratis.Arc.Commands;

#pragma warning disable SA1402 // File may only contain a single type

/// <summary>
/// Represents the result coming from executing a command.
/// </summary>
public class CommandResult
{
    /// <summary>
    /// Gets the longest <see cref="RetryAfter"/> a result reports, one hour.
    /// </summary>
    public static TimeSpan MaxRetryAfter { get; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Gets the <see cref="CorrelationId"/> associated with the command.
    /// </summary>
    public CorrelationId CorrelationId { get; init; } = CorrelationId.NotSet;

    /// <summary>
    /// Gets whether or not the command executed successfully.
    /// </summary>
    public bool IsSuccess => IsAuthorized && IsValid && !HasExceptions;

    /// <summary>
    /// Gets whether or not the command was authorized to execute.
    /// </summary>
    public bool IsAuthorized { get; set; } = true;

    /// <summary>
    /// Gets whether or not the command is valid.
    /// </summary>
    public bool IsValid => !ValidationResults.Any();

    /// <summary>
    /// Gets or sets whether or not there are any exceptions that occurred.
    /// </summary>
    public bool HasExceptions => ExceptionMessages.Any();

    /// <summary>
    /// Gets or sets any validation result.
    /// </summary>
    public IEnumerable<ValidationResult> ValidationResults { get; set; } = [];

    /// <summary>
    /// Gets or sets any exception messages that might have occurred.
    /// </summary>
    public IEnumerable<string> ExceptionMessages { get; set; } = [];

    /// <summary>
    /// Gets or sets the stack trace if there was an exception.
    /// </summary>
    public string ExceptionStackTrace { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the reason for authorization failure, if any.
    /// </summary>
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
    /// Gets or sets the server's hint for the minimum wait before resending the same request.
    /// </summary>
    /// <remarks>
    /// Only meaningful when <see cref="IsRetryable"/> is true. HTTP mirrors the delay in the
    /// <c>Retry-After</c> header as delta-seconds, rounded up. Any value is accepted when set, but the value read back,
    /// serialized and sent in the header is clamped to the range zero to <see cref="MaxRetryAfter"/>: a negative delay
    /// reads as <see cref="TimeSpan.Zero"/> and a longer one as <see cref="MaxRetryAfter"/>.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TimeSpan? RetryAfter { get => IsRetryable ? ClampRetryAfter(field) : null; set; }

    /// <summary>
    /// Gets or sets a value indicating whether no command handler was registered, so execution or validation did not run.
    /// </summary>
    public bool IsMissingHandler { get; set; }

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
        get => field is not null && HasExceptions && IsAuthorized && IsValid && !IsRetryable ? field : null;
        internal set;
    }

    /// <summary>
    /// Gets the server-only recovery summary, when operation declarations participated. This is not an HTTP contract.
    /// </summary>
    [JsonIgnore]
    public CommandRecoverySummary? Recovery { get; internal set; }

    /// <summary>
    /// Gets immutable server-only observations of started operations, without descriptor payloads.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<CommandOperationOutcome> OperationOutcomes { get; internal set; } = [];

    /// <summary>
    /// Gets a value indicating whether any operation's AfterCommit failed or was not reached. Server-only; never serialized.
    /// </summary>
    [JsonIgnore]
    public bool HasPostCommitOperationFailures => OperationOutcomes.Any(outcome => outcome.AfterCommit is CommandOperationAfterCommit.Failed or CommandOperationAfterCommit.BudgetExpired);

    /// <summary>Gets the command response without knowing its concrete generic type; never serialized as a separate field.</summary>
    [JsonIgnore]
    public object? ResponsePayload => ResponseValue;

    /// <summary>
    /// Gets or sets a value indicating whether authorization failed because its configuration or evaluation was unavailable,
    /// rather than because the caller was denied. Server-only; never serialized.
    /// </summary>
    internal bool AuthorizationConfigurationFailed { get; set; }

    /// <summary>Gets or sets the server-only first exception and its response mapping.</summary>
    internal ExceptionResponseCandidate? ExceptionResponseCandidate { get; set; }

    /// <summary>
    /// Gets the response value carried by this result, if any, boxed as an <see cref="object"/>. This lets a caller
    /// read the response without knowing its concrete generic type.
    /// </summary>
    protected internal virtual object? ResponseValue => null;

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a successful command execution.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Success(CorrelationId correlationId) => new() { CorrelationId = correlationId };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing an unauthorized command execution.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="reason">Optional reason for the authorization failure.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Unauthorized(CorrelationId correlationId, string? reason = default) => new() { CorrelationId = correlationId, IsAuthorized = false, AuthorizationFailureReason = reason ?? string.Empty };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a temporary failure that can succeed when retried.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="message">The message describing the failure.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Retryable(CorrelationId correlationId, string message) => new() { CorrelationId = correlationId, IsRetryable = true, ExceptionMessages = [message] };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a temporary failure with a retry delay.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="message">The message describing the failure.</param>
    /// <param name="retryAfter">The minimum wait before resending the same request.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Retryable(CorrelationId correlationId, string message, TimeSpan retryAfter)
    {
        var result = Retryable(correlationId, message);
        result.RetryAfter = retryAfter;
        return result;
    }

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a missing handler.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="type">The type of command that is missing a handler.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult MissingHandler(CorrelationId correlationId, Type type) => new() { CorrelationId = correlationId, IsMissingHandler = true, ExceptionMessages = [$"No handler found for command of type {type}"] };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing an error.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="message">The error message.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Error(CorrelationId correlationId, string message) => new() { CorrelationId = correlationId, ExceptionMessages = [message] };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a request body that could not be read or deserialized.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <returns>A <see cref="CommandResult"/> that is a validation failure (mapping to HTTP 400), carrying no internal detail.</returns>
    /// <remarks>
    /// A malformed or wrong-typed request body is a client error, not a server fault. This surfaces it as a
    /// validation failure (so the endpoint returns 400) without echoing the underlying parser message.
    /// </remarks>
    public static CommandResult InvalidBody(CorrelationId correlationId) => new()
    {
        CorrelationId = correlationId,
        ValidationResults = [ValidationResult.Error(
            "The request body could not be read or is not valid for this command.",
            reason: ValidationResultReason.MalformedRequest,
            reasonDetail: "Arc.CommandBody")]
    };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing an error.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="exception">The exception.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    public static CommandResult Error(CorrelationId correlationId, Exception exception) =>
        UnauthorizedCause.IsCauseOf(exception) || ReadModelKeyResolutionDenied.IsCauseOf(exception)
            ? Unauthorized(correlationId)
            : exception is AvailabilityNotDecidedException or ContextValueUnavailableException
                ? Retryable(correlationId, exception.Message)
                : new() { CorrelationId = correlationId, ExceptionMessages = [exception.Message], ExceptionStackTrace = exception.StackTrace ?? string.Empty, ExceptionResponseCandidate = exception is IValidationFailure ? null : new(exception) };

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> from an exception.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="exception">The exception to convert.</param>
    /// <returns>A <see cref="CommandResult"/>.</returns>
    /// <remarks>
    /// An exception implementing <see cref="IValidationFailure"/> represents invalid client input and becomes a
    /// validation failure (mapping to HTTP 400); any other exception becomes an error result (HTTP 500). This lets
    /// code running inside the pipeline reject a command as invalid without knowing how the result is serialized.
    /// </remarks>
    public static CommandResult FromException(CorrelationId correlationId, Exception exception) =>
        UnauthorizedCause.IsCauseOf(exception) || ReadModelKeyResolutionDenied.IsCauseOf(exception)
            ? Unauthorized(correlationId)
            : exception is IValidationFailure validationFailure
                ? new() { CorrelationId = correlationId, ValidationResults = [validationFailure.ValidationResult] }
                : Error(correlationId, exception);

    /// <summary>
    /// Merges the results of one or more <see cref="CommandResult"/> instances into this.
    /// </summary>
    /// <param name="commandResults">Params of <see cref="CommandResult"/> to merge with.</param>
    public void MergeWith(params CommandResult[] commandResults)
    {
        IsAuthorized = IsAuthorized && commandResults.All(r => r.IsAuthorized);
        AuthorizationConfigurationFailed |= commandResults.Any(result => result.AuthorizationConfigurationFailed);
        var retryAfter = commandResults.Select(result => result.RetryAfter).Append(RetryAfter).Max();

        // A temporary refusal only makes the whole result retryable when nothing in it is a permanent failure:
        // retrying cannot resolve an invalid, unauthorized or failed command, and must not be advertised as if it could.
        var merged = commandResults.Append(this).ToArray();
        IsRetryable = merged.Any(result => result.IsRetryable) && !merged.Any(IsPermanentFailure);
        RetryAfter = IsRetryable ? retryAfter : null;
        IsMissingHandler |= commandResults.Any(result => result.IsMissingHandler);
        if (string.IsNullOrEmpty(AuthorizationFailureReason))
        {
            AuthorizationFailureReason = commandResults.Select(r => r.AuthorizationFailureReason).FirstOrDefault(reason => !string.IsNullOrEmpty(reason)) ?? string.Empty;
        }

        ValidationResults = [.. ValidationResults, .. commandResults.SelectMany(r => r.ValidationResults)];
        if (!HasExceptions)
        {
            var firstFailure = commandResults.FirstOrDefault(result => result.HasExceptions);
            ExceptionResponseCandidate = firstFailure?.ExceptionResponseCandidate;
            ErrorCode = firstFailure?.ErrorCode;
            Feedback = firstFailure?.Feedback;
        }
        ExceptionMessages = [.. ExceptionMessages, .. commandResults.SelectMany(r => r.ExceptionMessages)];
        ExceptionStackTrace = string.Join(Environment.NewLine, new[] { ExceptionStackTrace }.Concat(commandResults.Select(r => r.ExceptionStackTrace)));
        if (ExceptionStackTrace.StartsWith(Environment.NewLine))
        {
            ExceptionStackTrace = ExceptionStackTrace[Environment.NewLine.Length..];
        }
    }

    /// <summary>
    /// Creates a <see cref="CommandResult"/> for an authorization configuration or evaluation failure.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <returns>An unauthorized <see cref="CommandResult"/> marked as a configuration failure.</returns>
    internal static CommandResult AuthorizationConfigurationFailure(CorrelationId correlationId) => new()
    {
        CorrelationId = correlationId,
        IsAuthorized = false,
        AuthorizationConfigurationFailed = true
    };

    /// <summary>
    /// Removes the response value carried by this result, if any. This lets a caller holding an untyped
    /// <see cref="CommandResult"/> remove the response without knowing its concrete generic type.
    /// </summary>
    /// <remarks>
    /// A response is bound onto the result the moment the handler produces it - before the command's execution scopes
    /// complete, and therefore before a transaction has committed. Anything failing after that point leaves a result
    /// that is not successful yet still carries a value the caller must not act on. This is the seam that lets the
    /// pipeline take that value back. The base result carries no response, so this does nothing.
    /// </remarks>
    protected internal virtual void ClearResponse()
    {
    }

    static bool IsPermanentFailure(CommandResult result) =>
        !result.IsAuthorized || !result.IsValid || (result.HasExceptions && !result.IsRetryable);

    static TimeSpan? ClampRetryAfter(TimeSpan? delay) =>
        delay is { } value ? (value < TimeSpan.Zero ? TimeSpan.Zero : value > MaxRetryAfter ? MaxRetryAfter : value) : null;
}

/// <summary>
/// Represents the result coming from executing a command with a response.
/// </summary>
/// <typeparam name="TResponse">Type of the data returned.</typeparam>
public class CommandResult<TResponse> : CommandResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CommandResult{T}"/> class.
    /// </summary>
    public CommandResult()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandResult{T}"/> class.
    /// </summary>
    /// <param name="response">The response.</param>
    public CommandResult(TResponse? response)
    {
        Response = response;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandResult{T}"/> class.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <param name="response">The response.</param>
    public CommandResult(CorrelationId correlationId, TResponse? response)
    {
        CorrelationId = correlationId;
        Response = response;
    }

    /// <summary>
    /// Gets or sets the optional response object that will be returned from the command handler.
    /// </summary>
    public TResponse? Response { get; set; }

    /// <inheritdoc/>
    protected internal override object? ResponseValue => Response;

    /// <summary>
    /// Creates a new <see cref="CommandResult"/> representing a successful command execution.
    /// </summary>
    /// <param name="correlationId">The <see cref="CorrelationId"/> associated with the command.</param>
    /// <returns>A <see cref="CommandResult{T}"/>.</returns>
    public static new CommandResult<TResponse> Success(CorrelationId correlationId) => new() { CorrelationId = correlationId };

    /// <inheritdoc/>
    protected internal override void ClearResponse() => Response = default;
}
