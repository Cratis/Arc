// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cratis.Arc.Validation;

/// <summary>
/// Restricts validation message arguments to wire-safe scalars without using polymorphic serialization.
/// </summary>
internal sealed class MessageArgumentsJsonConverter : JsonConverter<IReadOnlyDictionary<string, object>>
{
    const double MaxSafeInteger = 9_007_199_254_740_991;

    /// <inheritdoc/>
    public override IReadOnlyDictionary<string, object>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var arguments = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (ReadScalar(property.Value) is { } scalar)
            {
                arguments[property.Name] = scalar;
            }
        }
        return arguments;
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, IReadOnlyDictionary<string, object> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (name, argument) in value)
        {
            switch (argument)
            {
                case string text:
                    writer.WriteString(name, text);
                    break;
                case bool boolean:
                    writer.WriteBoolean(name, boolean);
                    break;
                case double number:
                    writer.WriteNumber(name, number);
                    break;
            }
        }
        writer.WriteEndObject();
    }

    /// <summary>
    /// Creates an immutable snapshot of the supported scalars.
    /// </summary>
    /// <param name="source">The supplied arguments.</param>
    /// <returns>The normalized, wire-safe arguments.</returns>
    internal static IReadOnlyDictionary<string, object> CopyScalars(IReadOnlyDictionary<string, object> source)
    {
        var arguments = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, value) in source)
        {
            switch (value)
            {
                case string or bool:
                    arguments[name] = value;
                    break;
                case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                    var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                    if (IsAllowed(number))
                    {
                        arguments[name] = number;
                    }
                    break;
            }
        }
        return new ScalarSnapshot(arguments);
    }

    /// <summary>
    /// Accepts a nonblank, already trimmed catalog ID without changing its spelling.
    /// </summary>
    /// <param name="value">The supplied ID.</param>
    /// <returns>The ID, or <see langword="null"/> if absent or invalid.</returns>
    internal static string? ValidMessageId(string? value) =>
        string.IsNullOrEmpty(value) || char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]) || value[0] == '\uFEFF' || value[^1] == '\uFEFF' ? null : value;

    static object? ReadScalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number when value.TryGetDouble(out var number) && IsAllowed(number) => number,
        _ => null
    };

    static bool IsAllowed(double number) =>
        double.IsFinite(number) && (Math.Truncate(number) != number || Math.Abs(number) <= MaxSafeInteger);

    /// <summary>
    /// Provides value equality to the validation record without changing its synthesized equality members.
    /// </summary>
    /// <param name="values">The snapshot of normalized arguments.</param>
    sealed class ScalarSnapshot(Dictionary<string, object> values) : ReadOnlyDictionary<string, object>(values)
    {
        /// <inheritdoc/>
        public override bool Equals(object? obj) => obj is ScalarSnapshot other && Count == other.Count &&
            this.All(entry => other.TryGetValue(entry.Key, out var value) && Equals(entry.Value, value));

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            var entriesHash = 0;
            foreach (var (key, value) in this)
            {
                // Entries can be inserted in any order.
                entriesHash ^= HashCode.Combine(StringComparer.Ordinal.GetHashCode(key), value);
            }
            return HashCode.Combine(Count, entriesHash);
        }
    }
}
