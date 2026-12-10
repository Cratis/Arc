// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Reactors;

/// <summary>
/// Marks a reactor so that commands it returns as side effects use the triggering event's occurrence time as their receipt instant.
/// </summary>
/// <remarks>Commands use the configured clock if the event has no occurrence time.</remarks>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ExecuteCommandsAtEventTimeAttribute : Attribute
{
    /// <summary>Determines whether a reactor opts into event-time receipts for returned commands.</summary>
    /// <param name="reactorType">The reactor type.</param>
    /// <returns>Whether the attribute is present on the reactor type or its base types.</returns>
    internal static bool IsAppliedTo(Type reactorType) => reactorType.IsDefined(typeof(ExecuteCommandsAtEventTimeAttribute), inherit: true);
}
