// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Arc.Validation;

/// <summary>
/// Represents the an failed validation rule.
/// </summary>
/// <param name="Severity">The <see cref="ValidationResultSeverity"/> of the result.</param>
/// <param name="Message">Message of the error.</param>
/// <param name="Members">Collection of camelCase field paths that caused the failure.</param>
/// <param name="State">State associated with the validation result.</param>
/// <remarks>
/// <see cref="State"/> belongs to whoever authored the rule - it carries FluentValidation's <c>WithState</c> value
/// straight through - so it is not where the framework says what kind of rejection this is. That is
/// <see cref="Reason"/>, and which specific thing within that category is <see cref="ReasonDetail"/>.
/// </remarks>
public record ValidationResult(ValidationResultSeverity Severity, string Message, IEnumerable<string> Members, object State)
{
    readonly IEnumerable<string> _members = JsonPathMembers.NormalizeMembers(Members);

    /// <summary>
    /// Gets the affected members, reported as camelCase field paths.
    /// </summary>
    public IEnumerable<string> Members
    {
        get => _members;
        init => _members = JsonPathMembers.NormalizeMembers(value);
    }

    /// <summary>
    /// Gets what composed this result. Defaults to <see cref="ValidationResultReason.Rule"/> - an authored rule
    /// rejected the input - so anything the framework composes on the application's behalf has to say so.
    /// </summary>
    public ValidationResultReason Reason { get; init; } = ValidationResultReason.Rule;

    /// <summary>
    /// Gets the identity of the specific thing that produced this result within its <see cref="Reason"/> category,
    /// or <see langword="null"/> when the reason carries no finer identity. <see cref="Reason"/> says a constraint rejected
    /// the command; this says <em>which</em> constraint - so a client can branch on identity instead of parsing
    /// <see cref="Message"/>, which is prose written for a human and free to change.
    /// </summary>
    /// <remarks>
    /// Deliberately a <see cref="string"/> and deliberately not named after any one reason: this type is Arc's
    /// general validation result, it does not depend on Chronicle, and every category is free to fill this in with
    /// whatever names its own rejections - a constraint name today, something else tomorrow.
    /// </remarks>
    public string? ReasonDetail { get; init; }

    /// <summary>
    /// Gets an optional, explicitly authored catalog message ID, separate from the identity of the rejection.
    /// </summary>
    [JsonPropertyName("messageId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MessageId
    {
        get;
        init => field = MessageArgumentsJsonConverter.ValidMessageId(value);
    }

    /// <summary>
    /// Gets optional named values for the message descriptor. Only strings, booleans and finite numbers
    /// (with JavaScript-safe integers) are retained. Do not supply rejected input or diagnostic data.
    /// </summary>
    [JsonPropertyName("messageArguments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(MessageArgumentsJsonConverter))]
    public IReadOnlyDictionary<string, object>? MessageArguments
    {
        get;
        init => field = value is null ? null : MessageArgumentsJsonConverter.CopyScalars(value);
    }

    /// <summary>
    /// Creates a new <see cref="ValidationResult"/> representing information.
    /// </summary>
    /// <param name="message">Message of the information.</param>
    /// <param name="members">Collection of member names that are related to the information.</param>
    /// <param name="state">State associated with the validation result.</param>
    /// <param name="reason">What composed the result. Defaults to <see cref="ValidationResultReason.Rule"/>.</param>
    /// <param name="reasonDetail">The identity of the specific thing within <paramref name="reason"/> that produced the result.</param>
    /// <returns>A <see cref="ValidationResult"/>.</returns>
    public static ValidationResult Information(string message, IEnumerable<string>? members = default, object? state = default, ValidationResultReason? reason = default, string? reasonDetail = default)
        => new(ValidationResultSeverity.Information, message, members ?? [], state!) { Reason = reason ?? ValidationResultReason.Rule, ReasonDetail = reasonDetail };

    /// <summary>
    /// Creates a new <see cref="ValidationResult"/> representing a warning.
    /// </summary>
    /// <param name="message">Message of the warning.</param>
    /// <param name="members">Collection of member names that caused the warning.</param>
    /// <param name="state">State associated with the validation result.</param>
    /// <param name="reason">What composed the result. Defaults to <see cref="ValidationResultReason.Rule"/>.</param>
    /// <param name="reasonDetail">The identity of the specific thing within <paramref name="reason"/> that produced the result.</param>
    /// <returns>A <see cref="ValidationResult"/>.</returns>
    public static ValidationResult Warning(string message, IEnumerable<string>? members = default, object? state = default, ValidationResultReason? reason = default, string? reasonDetail = default)
        => new(ValidationResultSeverity.Warning, message, members ?? [], state!) { Reason = reason ?? ValidationResultReason.Rule, ReasonDetail = reasonDetail };

    /// <summary>
    /// Creates a new <see cref="ValidationResult"/> representing an error.
    /// </summary>
    /// <param name="message">Message of the error.</param>
    /// <param name="members">Collection of member names that caused the error.</param>
    /// <param name="state">State associated with the validation result.</param>
    /// <param name="reason">What composed the result. Defaults to <see cref="ValidationResultReason.Rule"/>.</param>
    /// <param name="reasonDetail">The identity of the specific thing within <paramref name="reason"/> that produced the result.</param>
    /// <returns>A <see cref="ValidationResult"/>.</returns>
    public static ValidationResult Error(string message, IEnumerable<string>? members = default, object? state = default, ValidationResultReason? reason = default, string? reasonDetail = default)
        => new(ValidationResultSeverity.Error, message, members ?? [], state!) { Reason = reason ?? ValidationResultReason.Rule, ReasonDetail = reasonDetail };

    /// <summary>
    /// Creates an error with named values for its message descriptor.
    /// </summary>
    /// <param name="message">Message for clients that do not format the descriptor.</param>
    /// <param name="members">Collection of member names that caused the error.</param>
    /// <param name="state">State associated with the validation result.</param>
    /// <param name="reason">What composed the result, or <see langword="null"/> for <see cref="ValidationResultReason.Rule"/>.</param>
    /// <param name="reasonDetail">The identity of the specific thing within <paramref name="reason"/>.</param>
    /// <param name="messageArguments">Named scalar values for the message descriptor.</param>
    /// <returns>A <see cref="ValidationResult"/>.</returns>
    public static ValidationResult Error(string message, IEnumerable<string>? members, object? state, ValidationResultReason? reason, string? reasonDetail, IReadOnlyDictionary<string, object>? messageArguments)
        => Error(message, members, state, reason, reasonDetail) with { MessageArguments = messageArguments };
}
