// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Concepts;

namespace Cratis.Arc.Availability;

/// <summary>
/// Binds the arguments of a <see cref="PartQuestion"/> to the types the part declares, so a preview reads the same values an execution does.
/// </summary>
/// <remarks>
/// JSON carries a GUID as text, while an executing command carries it as a <see cref="Guid"/>; a context value keyed by it must find the
/// same row in both. Only GUIDs, and concepts over them, are bound. Text that is not a GUID is kept as it was sent and is never replaced
/// by a default, so it cannot match anything an execution would.
/// </remarks>
static class PreviewArguments
{
    /// <summary>
    /// Binds the arguments to the public properties the part declares.
    /// </summary>
    /// <param name="part">The part the question is about.</param>
    /// <param name="arguments">The arguments as the caller sent them.</param>
    /// <returns>The arguments, with values bound where the part declares a GUID.</returns>
    public static IReadOnlyDictionary<string, object?> Bind(Type part, IReadOnlyDictionary<string, object?> arguments)
    {
        if (arguments.Count == 0)
        {
            return arguments;
        }

        var bound = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in arguments)
        {
            var property = part.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            bound[name] = property is null || property.GetIndexParameters().Length > 0 || value is not string text
                ? value
                : BindText(text, property.PropertyType);
        }

        return bound;
    }

    static object BindText(string text, Type declared)
    {
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        if (type == typeof(Guid))
        {
            return Guid.TryParse(text, out var guid) ? guid : text;
        }

        if (type.IsConcept() && type.GetConceptValueType() == typeof(Guid) && Guid.TryParse(text, out var value))
        {
            return ConceptFactory.CreateConceptInstance(type, value);
        }

        return text;
    }
}
