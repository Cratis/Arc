// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// Defines how far a caller may override availability for its own requests.
/// </summary>
/// <remarks>
/// Suspensions are never overridable, whatever the permission.
/// </remarks>
public enum AvailabilityOverridePermission
{
    /// <summary>
    /// The caller may not override anything. Overrides it sends are dropped.
    /// </summary>
    None = 0,

    /// <summary>
    /// The caller may switch parts and audiences off, never on.
    /// </summary>
    Narrow = 1,

    /// <summary>
    /// The caller may switch parts and audiences on and off.
    /// </summary>
    Widen = 2
}
