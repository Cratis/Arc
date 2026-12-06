// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>A disjunction of CLDR cardinal rule conditions.</summary>
/// <param name="alternatives">Alternatives input.</param>
internal sealed class CardinalRule(CardinalRule.Relation[][] alternatives)
{
    /// <summary>Reads the compiled alternatives.</summary>
    /// <param name="node">Node input.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal static CardinalRule Read(JsonElement node) => new(NonEmpty(node).Select(group => NonEmpty(group).Select(Relation.Read).ToArray()).ToArray());

    /// <summary>Tests a rounded absolute number against the alternatives.</summary>
    /// <param name="rounded">Rounded input.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal bool Matches(decimal rounded) => alternatives.Any(group => group.All(term => term.Matches(rounded)));

    static JsonElement[] NonEmpty(JsonElement array)
    {
        var items = array.Items();
        CatalogJson.Require(items.Length > 0);
        return items;
    }

    /// <summary>An integer membership test on a CLDR operand.</summary>
    /// <param name="Operand">Operand input.</param>
    /// <param name="Modulus">Modulus input.</param>
    /// <param name="Negated">Negated input.</param>
    /// <param name="Ranges">Ranges input.</param>
    internal sealed record Relation(char Operand, int Modulus, bool Negated, (int Low, int High)[] Ranges)
    {
        /// <summary>Reads an operand, optional modulus, negation and inclusive ranges.</summary>
        /// <param name="node">Node input.</param>
        /// <returns>The decoded or evaluated result.</returns>
        internal static Relation Read(JsonElement node)
        {
            var fields = node.Items(4);
            var operand = fields[0].Text();
            CatalogJson.Require(operand.Length == 1 && "nivwfte".Contains(operand[0], StringComparison.Ordinal));
            CatalogJson.Require(fields[2].ValueKind is JsonValueKind.True or JsonValueKind.False);
            var ranges = NonEmpty(fields[3]).Select(item =>
            {
                var pair = item.Items(2);
                var low = pair[0].Integer(0, int.MaxValue);
                return (low, pair[1].Integer(low, int.MaxValue));
            }).ToArray();
            return new(operand[0], fields[1].Integer(0, int.MaxValue), fields[2].GetBoolean(), ranges);
        }

        /// <summary>Evaluates the CLDR membership test.</summary>
        /// <param name="number">Number input.</param>
        /// <returns>The decoded or evaluated result.</returns>
        internal bool Matches(decimal number)
        {
            var operand = Operand switch
            {
                'n' => number,
                'i' => decimal.Truncate(number),
                'e' => 0,
                _ => FractionOperand(number)
            };
            if (Modulus > 0) operand %= Modulus;
            return Negated != (operand == decimal.Truncate(operand) && Ranges.Any(range => operand >= range.Low && operand <= range.High));
        }

        decimal FractionOperand(decimal number)
        {
            var fraction = (number - decimal.Truncate(number)).ToString("0.###", CultureInfo.InvariantCulture);
            if (fraction.Length == 1) return 0;
            return Operand is 'v' or 'w' ? fraction.Length - 2 : int.Parse(fraction.AsSpan(2), CultureInfo.InvariantCulture);
        }
    }
}
