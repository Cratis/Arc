// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Cratis.Arc.Localization;

/// <summary>
/// Parses and applies the language ranges and quality weights described by RFC 9110.
/// </summary>
/// <param name="ranges">The header ranges, with duplicates removed.</param>
internal sealed partial class AcceptLanguage(AcceptLanguage.Preference[] ranges)
{
    const int MaximumBytes = 8 * 1024;
    const int MaximumEntries = 32;

    /// <summary>
    /// Parses a bounded header in input order, retaining the best occurrence of each range.
    /// </summary>
    /// <param name="header">The combined Accept-Language header.</param>
    /// <param name="aliases">The configured aliases.</param>
    /// <returns>The preferences, or an empty set if the header is missing or too large.</returns>
    internal static AcceptLanguage Read(string? header, LanguageAliases aliases)
    {
        if (header is null || header.Length > MaximumBytes || Encoding.UTF8.GetByteCount(header) > MaximumBytes)
        {
            return new([]);
        }

        var entries = new Dictionary<string, Preference>(StringComparer.OrdinalIgnoreCase);
        Span<Range> items = stackalloc Range[MaximumEntries + 1];
        var count = header.AsSpan().Split(items, ',');
        for (var index = 0; index < Math.Min(count, MaximumEntries); index++)
        {
            if (ReadEntry(header.AsSpan()[items[index]], index, aliases) is { } entry &&
                (!entries.TryGetValue(entry.Language, out var previous) || entry.Preference.Quality > previous.Quality))
            {
                entries[entry.Language] = entry.Preference;
            }
        }

        return new([.. entries.Values.OrderByDescending(range => range.Quality).ThenBy(range => range.Index)]);
    }

    /// <summary>
    /// Checks the syntax of an RFC 4647 basic language range (other than the wildcard).
    /// </summary>
    /// <param name="language">The language range.</param>
    /// <returns>Whether the range has valid syntax.</returns>
    internal static bool IsBasicRange(string language)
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

    /// <summary>
    /// Selects a supported language from the positive ranges in priority order.
    /// </summary>
    /// <param name="matcher">The concrete tag matcher.</param>
    /// <param name="defaultTag">The supported default.</param>
    /// <param name="supported">The ordered supported tags.</param>
    /// <returns>A match, or null so the next provider can run.</returns>
    internal string? Match(LanguageTagMatcher matcher, string defaultTag, string[] supported)
    {
        foreach (var range in ranges)
        {
            if (range.Quality == 0)
            {
                break;
            }

            var match = range.Tag == "*" ? FirstEligible(defaultTag, supported) : matcher.MatchBase(range.Tag, IsEligible);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the eligible default, or first eligible tag in configured order, if any.
    /// </summary>
    /// <param name="defaultTag">The supported default.</param>
    /// <param name="supported">The ordered supported tags.</param>
    /// <returns>The first eligible tag, or null if all are excluded.</returns>
    internal string? FirstEligible(string defaultTag, string[] supported) =>
        IsEligible(defaultTag) ? defaultTag : supported.FirstOrDefault(IsEligible);

    static (string Language, Preference Preference)? ReadEntry(ReadOnlySpan<char> item, int index, LanguageAliases aliases)
    {
        var separator = item.IndexOf(';');
        var language = (separator < 0 ? item : item[..separator]).Trim(" \t").ToString();
        if (language != "*" && !IsBasicRange(language))
        {
            return null;
        }

        var quality = separator < 0 ? 1000 : ReadQuality(item[(separator + 1)..].Trim(" \t"));
        return quality >= 0 && LanguageTag.BaseOfRange(language) is { } tag
            ? (language, new Preference(tag, tag == "*" ? tag : aliases.Resolve(tag), quality, index))
            : null;
    }

    static int ReadQuality(ReadOnlySpan<char> parameter) => QualityParameter().IsMatch(parameter)
        ? (int)(decimal.Parse(parameter[2..], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * 1000)
        : -1;

    static int Specificity(string range, string supported) => range switch
    {
        "*" => 0,
        _ when supported.Equals(range, StringComparison.OrdinalIgnoreCase) => range.Length,
        _ when supported.Length > range.Length && supported[range.Length] == '-' && supported.StartsWith(range, StringComparison.OrdinalIgnoreCase) => range.Length,
        _ => -1
    };

    [GeneratedRegex(@"\A[qQ]=(0(\.[0-9]{0,3})?|1(\.0{0,3})?)\z", RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
    private static partial Regex QualityParameter();

    bool IsEligible(string tag)
    {
        var positive = -1;
        var excluded = -1;
        foreach (var range in ranges)
        {
            var specificity = Math.Max(Specificity(range.Tag, tag), Specificity(range.Alias, tag));
            if (range.Quality == 0)
            {
                excluded = Math.Max(excluded, specificity);
            }
            else
            {
                positive = Math.Max(positive, specificity);
            }
        }

        return excluded < 0 || positive > excluded;
    }

    /// <summary>
    /// A header preference and its original position.
    /// </summary>
    /// <param name="Tag">The normalized basic range.</param>
    /// <param name="Alias">The explicit alias of the range, if any.</param>
    /// <param name="Quality">The weight in thousandths.</param>
    /// <param name="Index">The original header index.</param>
    internal readonly record struct Preference(string Tag, string Alias, int Quality, int Index);
}
