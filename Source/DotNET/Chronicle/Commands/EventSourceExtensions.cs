// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Reflection;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Provides extension methods for working with event sources in command contexts.
/// </summary>
public static class EventSourceExtensions
{
    static readonly Type _genericEventSourceIdDefinition = typeof(EventSourceId<>);

    /// <summary>
    /// Determines whether the command has an event source ID associated with it.
    /// </summary>
    /// <param name="command">The command to check for an event source ID.</param>
    /// <returns>True if the command has an event source ID; otherwise, false.</returns>
    public static bool HasEventSourceId(this object command) =>
        command.GetType().GetProperties().Any(p => p.IsEventSourceKeyProperty()) ||
            ((command is ITuple tuple) && tuple.HasEventSourceId());

    /// <summary>
    /// Determines whether the tuple has an event source ID.
    /// </summary>
    /// <param name="tuple">The tuple to check.</param>
    /// <returns>True if the tuple has an event source ID; otherwise, false.</returns>
    public static bool HasEventSourceId(this ITuple tuple)
    {
        var values = new List<object?>();
        for (var i = 0; i < tuple.Length; i++)
        {
            values.Add(tuple[i]);
        }

        return values.Exists(IsEventSourceIdValue);
    }

    /// <summary>
    /// Gets the event source ID associated with the command.
    /// </summary>
    /// <param name="command">The command to get the event source ID from.</param>
    /// <returns>The event source ID.</returns>
    public static EventSourceId GetEventSourceId(this object command) => command.GetEventSourceIdWithDeclaredType(out _);

    /// <summary>
    /// Gets the event source ID associated with the command, along with the type the command declares it as.
    /// </summary>
    /// <param name="command">The command to get the event source ID from.</param>
    /// <param name="declaredType">The type of the key property or tuple element holding the id, or <see langword="null"/> when the command has none.</param>
    /// <returns>The event source ID.</returns>
    internal static EventSourceId GetEventSourceIdWithDeclaredType(this object command, out Type? declaredType) =>
        command.GetEventSourceIdWithDeclaredType(out declaredType, out _);

    /// <summary>
    /// Returns the raw key already read at the event-source selection site, without discovering properties again.
    /// </summary>
    /// <param name="command">The command to inspect.</param>
    /// <param name="declaredType">The selected key's declared type.</param>
    /// <param name="rawKey">The original selected value, including null.</param>
    /// <returns>The resolved event source id.</returns>
    internal static EventSourceId GetEventSourceIdWithDeclaredType(this object command, out Type? declaredType, out object? rawKey)
    {
        var eventSourceId = EventSourceId.Unspecified;
        declaredType = null;
        rawKey = null;

        if (command is ITuple tuple)
        {
            var values = new List<object?>();
            for (var i = 0; i < tuple.Length; i++)
            {
                values.Add(tuple[i]);
            }

            var id = values.Find(IsEventSourceIdValue);
            if (id is not null)
            {
                declaredType = id.GetType();
                rawKey = id;
                eventSourceId = ToEventSourceIdOrUnspecified(id);
            }
        }
        else
        {
            var property = SelectEventSourceKeyProperty(command.GetType().GetProperties(), providesItself: false);

            if (property is not null)
            {
                declaredType = property.PropertyType;
                var value = property.GetValue(command);
                rawKey = value;
                if (value is not null)
                {
                    eventSourceId = ToEventSourceIdOrUnspecified(value);
                }
            }
        }

        return eventSourceId;
    }

    /// <summary>
    /// Determines whether the given property is the command's event source key — an <see cref="EventSourceId"/>, a
    /// generic <see cref="EventSourceId{T}"/> subtype, or a property carrying the <see cref="KeyAttribute"/>. For a
    /// positional record, the key attribute can be carried by the matching primary-constructor parameter instead.
    /// </summary>
    /// <param name="property">The property to check.</param>
    /// <returns>True if the property is the event source key; otherwise, false.</returns>
    internal static bool IsEventSourceKeyProperty(this PropertyInfo property) =>
        property.IsEventSourceIdTyped() || property.IsExplicitEventSourceKey();

    /// <summary>
    /// Selects the property that supplies the command's event source: the first explicit key, then, unless the command
    /// provides its own event source id, the first property typed as an event source id.
    /// </summary>
    /// <param name="properties">The command's properties, in reflection order.</param>
    /// <param name="providesItself">Whether the command implements <see cref="ICanProvideEventSourceId"/>.</param>
    /// <returns>The selected property, or null when none supplies the event source.</returns>
    internal static PropertyInfo? SelectEventSourceKeyProperty(IEnumerable<PropertyInfo> properties, bool providesItself)
    {
        var all = properties as IReadOnlyList<PropertyInfo> ?? [.. properties];
        return all.FirstOrDefault(IsExplicitEventSourceKey)
            ?? (providesItself ? null : all.FirstOrDefault(IsEventSourceIdTyped));
    }

    static bool IsEventSourceIdTyped(this PropertyInfo property) =>
        property.PropertyType.IsAssignableTo(typeof(EventSourceId)) || IsGenericEventSourceIdType(property.PropertyType);

    internal static bool IsExplicitEventSourceKey(this PropertyInfo property) =>
        property.HasAttribute<KeyAttribute>() || HasKeyAttributeOnMatchingConstructorParameter(property);

    /// <summary>
    /// Determines whether the given value is an <see cref="EventSourceId"/> or a generic <see cref="EventSourceId{T}"/> subtype.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <returns>True if the value is an event source ID; otherwise, false.</returns>
    internal static bool IsEventSourceIdValue(object? value) =>
        value is EventSourceId || (value is not null && IsGenericEventSourceIdType(value.GetType()));

    /// <summary>
    /// Converts a value to an <see cref="EventSourceId"/>, handling direct instances, generic <see cref="EventSourceId{T}"/> subtypes via their implicit operator, and falling back to <see cref="object.ToString"/>.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The corresponding <see cref="EventSourceId"/>.</returns>
    internal static EventSourceId ToEventSourceId(object value)
    {
        if (value is EventSourceId esId)
        {
            return esId;
        }

        if (IsGenericEventSourceIdType(value.GetType()))
        {
            var type = value.GetType();
            while (type is not null)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == _genericEventSourceIdDefinition)
                {
                    var op = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == "op_Implicit" && m.ReturnType == typeof(EventSourceId));
                    if (op is not null)
                    {
                        return (EventSourceId)op.Invoke(null, [value])!;
                    }
                }

                type = type.BaseType;
            }
        }

        return value.ToString()!;
    }

    static bool HasKeyAttributeOnMatchingConstructorParameter(PropertyInfo property) =>
        property.DeclaringType?
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .SelectMany(_ => _.GetParameters())
            .Any(_ =>
                _.Name == property.Name &&
                _.ParameterType == property.PropertyType &&
                _.GetCustomAttribute<KeyAttribute>() is not null) == true;

    /// <summary>
    /// Converts a value to an <see cref="EventSourceId"/>, returning <see cref="EventSourceId.Unspecified"/> when the
    /// conversion fails.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>The corresponding <see cref="EventSourceId"/>, or <see cref="EventSourceId.Unspecified"/> when conversion fails.</returns>
    /// <remarks>
    /// A key value whose underlying concept is null (for example a generic <see cref="EventSourceId{T}"/> or a concept
    /// wrapping a null value) would throw inside the implicit conversion. Extracting the event source id runs before
    /// any command filter, so a throw here would surface as an unhandled server error (HTTP 500) for hostile or partial
    /// command input. Treat an unconvertible key as an unspecified id instead, letting the command flow reach the
    /// validation and read-model resolution stages that turn it into a clean response.
    /// </remarks>
    static EventSourceId ToEventSourceIdOrUnspecified(object value)
    {
        try
        {
            return ToEventSourceId(value);
        }
        catch (Exception)
        {
            return EventSourceId.Unspecified;
        }
    }

    static bool IsGenericEventSourceIdType(Type? type)
    {
        if (type is null) return false;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == _genericEventSourceIdDefinition) return true;
        return IsGenericEventSourceIdType(type.BaseType);
    }
}
