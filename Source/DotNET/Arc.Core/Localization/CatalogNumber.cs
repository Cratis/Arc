// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;

namespace Cratis.Arc.Localization;

/// <summary>A portable scalar with a round-trip decimal representation.</summary>
/// <param name="Value">The shortest decimal value that round-trips to the argument.</param>
/// <param name="Negative">Whether the original number has a negative sign, including negative zero.</param>
internal readonly record struct CatalogNumber(decimal Value, bool Negative)
{
    /// <summary>Gets the absolute value rounded to the default three decimal places.</summary>
    internal decimal Rounded => decimal.Round(Math.Abs(Value), 3, MidpointRounding.AwayFromZero);

    /// <summary>Gets the ungrouped invariant decimal representation.</summary>
    internal string Plain => Value.ToString("0.############################", CultureInfo.InvariantCulture);

    /// <summary>Normalizes a supported numeric argument.</summary>
    /// <param name="value">The value to decode.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal static CatalogNumber? From(object? value)
    {
        if (value is not (byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)) return null;
        var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        var magnitude = Math.Abs(number);
        if (!double.IsFinite(number) || magnitude > 9007199254740991d || magnitude is > 0 and < 0.000001) return null;
        var digits = decimal.Parse(number.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return new(digits, double.IsNegative(number));
    }
}
