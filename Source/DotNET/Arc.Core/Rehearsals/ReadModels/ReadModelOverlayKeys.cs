// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Rehearsals.ReadModels;

/// <summary>
/// Turns the canonical keys Chronicle records for removed read model instances into key values.
/// </summary>
/// <remarks>
/// Chronicle records the key of a removed instance as invariant text: a GUID in its lowercase form, a number in its
/// invariant form and a string as it is.
/// </remarks>
public static class ReadModelOverlayKeys
{
    /// <summary>
    /// The marker, and version, Chronicle starts the canonical encoding of a composite key with.
    /// </summary>
    public const string CompositeKeyPrefix = "~k1:";

    /// <summary>
    /// Check whether a canonical key is the encoding of a composite key.
    /// </summary>
    /// <param name="key">The canonical key.</param>
    /// <returns>True for the encoding of a composite key.</returns>
    /// <remarks>
    /// Chronicle encodes a composite key as <see cref="CompositeKeyPrefix"/> followed by its parts. It keeps the same encoding
    /// with the instance, so a removed instance with a composite key is matched on that encoding, never on its parts.
    /// </remarks>
    public static bool IsCompositeKey(string key) => key.StartsWith(CompositeKeyPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Parse a canonical key into a value of the type of a key member.
    /// </summary>
    /// <param name="key">The canonical key.</param>
    /// <param name="type">The type of the key member, possibly a concept.</param>
    /// <returns>The value, or <see langword="null"/> when the key does not parse into the type.</returns>
    public static object? Parse(string key, Type type)
    {
        if (type.IsConcept())
        {
            return ParsePrimitive(key, type.GetConceptValueType()) is { } value ? ConceptFactory.CreateConceptInstance(type, value) : null;
        }

        return ParsePrimitive(key, type);
    }

    static object? ParsePrimitive(string key, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string))
        {
            return key;
        }

        if (type == typeof(Guid))
        {
            return Guid.TryParse(key, out var guid) ? guid : null;
        }

        if (!typeof(IConvertible).IsAssignableFrom(type) || type.IsEnum)
        {
            return null;
        }

        try
        {
            return Convert.ChangeType(key, type, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }
}
