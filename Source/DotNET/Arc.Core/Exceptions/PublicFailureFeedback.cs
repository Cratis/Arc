// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Arc.Validation;

namespace Cratis.Arc.Exceptions;

/// <summary>
/// Catalog feedback deliberately supplied by an exception response mapper for a public failure.
/// </summary>
public sealed record PublicFailureFeedback
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PublicFailureFeedback"/> class.
    /// </summary>
    /// <param name="messageId">A nonblank, trimmed application catalog ID.</param>
    /// <param name="messageArguments">Optional named public scalars; never pass exception or diagnostic detail.</param>
    public PublicFailureFeedback(string? messageId, IReadOnlyDictionary<string, object>? messageArguments = null)
    {
        MessageId = MessageArgumentsJsonConverter.ValidMessageId(messageId);
        MessageArguments = MessageId is null || messageArguments is null ? null : MessageArgumentsJsonConverter.CopyScalars(messageArguments);
    }

    /// <summary>
    /// Gets the authored catalog ID, or <see langword="null"/> if it is blank, untrimmed or absent.
    /// </summary>
    [JsonPropertyName("messageId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MessageId { get; }

    /// <summary>
    /// Gets the immutable snapshot of optional named public scalars.
    /// </summary>
    [JsonPropertyName("messageArguments")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(MessageArgumentsJsonConverter))]
    public IReadOnlyDictionary<string, object>? MessageArguments { get; }
}
