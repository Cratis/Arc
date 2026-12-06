// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>Shape checks for the versioned catalog document.</summary>
internal static class CatalogJson
{
    /// <summary>Rejects malformed artifact data.</summary>
    /// <param name="valid">Whether the artifact meets the required condition.</param>
    /// <exception cref="JsonException">The artifact failed validation.</exception>
    internal static void Require(bool valid)
    {
        if (!valid) throw new JsonException("Invalid portable catalog.");
    }

    /// <summary>Reads a required JSON string.</summary>
    /// <param name="value">The value to decode.</param>
    /// <returns>The decoded or evaluated result.</returns>
    /// <exception cref="JsonException">The field is not a JSON string.</exception>
    internal static string Text(this JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new JsonException();

    /// <summary>Checks array kind and optional fixed arity.</summary>
    /// <param name="value">The value to decode.</param>
    /// <param name="count">The required arity, if fixed.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal static JsonElement[] Items(this JsonElement value, int? count = null)
    {
        Require(value.ValueKind == JsonValueKind.Array && (count == null || count == value.GetArrayLength()));
        return [.. value.EnumerateArray()];
    }

    /// <summary>Builds an ordinal map, rejecting duplicate keys.</summary>
    /// <param name="value">The value to decode.</param>
    /// <param name="read">Decodes one property value.</param>
    /// <typeparam name="T">Decoded value type.</typeparam>
    /// <returns>The decoded or evaluated result.</returns>
    internal static Dictionary<string, T> Map<T>(this JsonElement value, Func<JsonElement, T> read)
    {
        Require(value.ValueKind == JsonValueKind.Object);
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject()) Require(result.TryAdd(property.Name, read(property.Value)));
        return result;
    }

    /// <summary>Checks required fields and rejects unknown fields.</summary>
    /// <param name="value">The value to decode.</param>
    /// <param name="names">The exact set of permitted and required fields.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal static Dictionary<string, JsonElement> Fields(this JsonElement value, params string[] names)
    {
        var fields = value.Map(element => element);
        Require(fields.Count == names.Length && names.All(fields.ContainsKey));
        return fields;
    }

    /// <summary>Reads an integer within the accepted range.</summary>
    /// <param name="value">The value to decode.</param>
    /// <param name="min">Inclusive minimum.</param>
    /// <param name="max">Inclusive maximum.</param>
    /// <returns>The decoded or evaluated result.</returns>
    /// <exception cref="JsonException">The field is not an integer within the accepted range.</exception>
    internal static int Integer(this JsonElement value, int min, int max) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number >= min && number <= max ? number : throw new JsonException();
}
