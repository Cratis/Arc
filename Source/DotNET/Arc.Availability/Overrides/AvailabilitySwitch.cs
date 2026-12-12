// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Defines what an override switches for one entry: the two bits of the entry in the v1 encoding.
/// </summary>
public enum AvailabilitySwitch
{
    /// <summary>
    /// Nothing is switched (<c>00</c>); the gates decide.
    /// </summary>
    None = 0,

    /// <summary>
    /// The audience is held, or the part is available whatever its gates say (<c>01</c>).
    /// </summary>
    On = 1,

    /// <summary>
    /// The audience is not held, or the part is not available (<c>10</c>).
    /// </summary>
    Off = 2
}
