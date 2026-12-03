// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>
/// Parses the language ranges and quality weights described by RFC 9110.
/// </summary>
internal static class AcceptLanguage
{
    /// <summary>
    /// Reads valid, positively weighted language ranges in header order.
    /// </summary>
    /// <param name="header">The Accept-Language header.</param>
    /// <returns>The valid ranges with their weights (out of 1000).</returns>
    internal static IEnumerable<(string Language, int Quality)> Read(string header)
    {
        foreach (var item in header.Split(','))
        {
            var separator = item.IndexOf(';');
            var language = separator < 0 ? item.Trim() : item[..separator].Trim();
            if (language != "*" && !IsLanguageTag(language))
            {
                continue;
            }

            var quality = separator < 0 ? 1000 : ReadQuality(item.AsSpan(separator + 1).Trim());
            if (quality > 0)
            {
                yield return (language, quality);
            }
        }
    }

    /// <summary>
    /// Checks the syntax of a basic language range without constructing a culture from untrusted input.
    /// </summary>
    /// <param name="language">The language range.</param>
    /// <returns>Whether the range has valid syntax.</returns>
    internal static bool IsLanguageTag(string language)
    {
        var first = true;
        var length = 0;
        foreach (var character in language)
        {
            if (character == '-' && length > 0)
            {
                first = false;
                length = 0;
            }
            else if ((first ? char.IsAsciiLetter(character) : char.IsAsciiLetterOrDigit(character)) && length < 8)
            {
                length++;
            }
            else
            {
                return false;
            }
        }

        return length > 0;
    }

    static int ReadQuality(ReadOnlySpan<char> parameter)
    {
        if (!parameter.StartsWith("q=", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var value = parameter[2..];
        if (value.IsEmpty || value[0] is not ('0' or '1') || (value.Length > 1 && (value[1] != '.' || value.Length > 5)))
        {
            return 0;
        }

        var whole = (value[0] - '0') * 1000;
        var fraction = 0;
        for (var index = 2; index < value.Length; index++)
        {
            if (!char.IsAsciiDigit(value[index]))
            {
                return 0;
            }
            fraction = (fraction * 10) + (value[index] - '0');
        }

        var thousandths = value.Length switch { 3 => fraction * 100, 4 => fraction * 10, _ => fraction };
        var quality = whole + thousandths;
        return quality <= 1000 ? quality : 0;
    }
}
