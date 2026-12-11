// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Switching;

/// <summary>
/// Converts <see cref="AvailabilityOverridePermission"/> to and from its wire form: <c>none</c>, <c>narrow</c> or <c>widen</c>.
/// </summary>
public static class AvailabilityOverridePermissions
{
    /// <summary>
    /// Gets the wire form of a permission.
    /// </summary>
    /// <param name="permission">The permission.</param>
    /// <returns>The lowercase wire form.</returns>
    public static string ToWire(this AvailabilityOverridePermission permission) => permission switch
    {
        AvailabilityOverridePermission.Narrow => "narrow",
        AvailabilityOverridePermission.Widen => "widen",
        _ => "none"
    };

    /// <summary>
    /// Parses the wire form of a permission, exactly as written.
    /// </summary>
    /// <param name="value">The wire form.</param>
    /// <param name="permission">The permission, <see cref="AvailabilityOverridePermission.None"/> when the value is not recognized.</param>
    /// <returns><see langword="true"/> if the value is a wire form; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? value, out AvailabilityOverridePermission permission)
    {
        permission = value switch
        {
            "narrow" => AvailabilityOverridePermission.Narrow,
            "widen" => AvailabilityOverridePermission.Widen,
            _ => AvailabilityOverridePermission.None
        };
        return string.Equals(value, "none", StringComparison.Ordinal) || permission != AvailabilityOverridePermission.None;
    }

    /// <summary>
    /// Gets the lesser of two permissions.
    /// </summary>
    /// <param name="permission">One permission.</param>
    /// <param name="other">The other permission.</param>
    /// <returns>The permission that allows less.</returns>
    public static AvailabilityOverridePermission AtMost(this AvailabilityOverridePermission permission, AvailabilityOverridePermission other) =>
        (AvailabilityOverridePermission)Math.Min((int)permission, (int)other);
}
