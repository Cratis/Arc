// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>Locale-specific decimal symbols, groups and cardinal rules.</summary>
/// <param name="node">The compiled JSON node.</param>
internal sealed class CatalogNumberProfile(JsonElement node)
{
    readonly Dictionary<string, JsonElement> _fields = node.Fields("primary", "secondary", "minimum", "decimal", "group", "minus", "digits", "rules");

    /// <summary>Builds the formatter used by number and pound instructions.</summary>
    /// <returns>The decoded or evaluated result.</returns>
    internal Func<CatalogNumber, string> GroupedFormatter()
    {
        var primary = _fields["primary"].Integer(1, 9);
        var secondary = _fields["secondary"].Integer(1, 9);
        var minimum = _fields["minimum"].Integer(1, 9);
        var digits = _fields["digits"].Items(10).Select(entry => entry.Text()).ToArray();
        var separator = _fields["decimal"].Text();
        var group = _fields["group"].Text();
        var minus = _fields["minus"].Text();
        return number =>
        {
            var parts = number.Rounded.ToString("0.###", CultureInfo.InvariantCulture).Split('.');
            var integer = parts[0];
            var groups = new List<string>();
            var end = integer.Length;
            if (end >= primary + minimum)
            {
                groups.Add(Localize(integer[(end - primary)..]));
                end -= primary;
                while (end > secondary)
                {
                    groups.Add(Localize(integer[(end - secondary)..end]));
                    end -= secondary;
                }
            }
            groups.Add(Localize(integer[..end]));
            groups.Reverse();
            return (number.Negative ? minus : string.Empty) + string.Join(group, groups) + (parts.Length == 1 ? string.Empty : separator + Localize(parts[1]));
        };

        string Localize(string ascii) => string.Concat(ascii.Select(digit => digits[digit - '0']));
    }

    /// <summary>Builds a cardinal category selector from pinned rule data.</summary>
    /// <returns>The decoded or evaluated result.</returns>
    internal Func<CatalogNumber, string> CardinalSelector()
    {
        var rules = _fields["rules"].Map(CardinalRule.Read);
        CatalogJson.Require(rules.Keys.All(key => key == "zero" || key == "one" || key == "two" || key == "few" || key == "many"));
        return number => rules.FirstOrDefault(rule => rule.Value.Matches(number.Rounded)).Key ?? "other";
    }
}
