// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace Cratis.Arc.Localization;

/// <summary>
/// Validates concrete UI tags and removes suffixes that cannot select a UI language.
/// </summary>
internal static partial class LanguageTag
{
    /// <summary>
    /// Gets the base of a syntactically valid concrete tag, without substituting deprecated languages.
    /// </summary>
    /// <param name="tag">The tag to validate.</param>
    /// <returns>The base tag, or null if the tag cannot select a UI language.</returns>
    internal static string? GetBase(string? tag)
    {
        if (tag is null || tag.Length > 35 || tag.AsSpan().Count('-') >= 8)
        {
            return null;
        }

        try
        {
            var match = ConcreteTag().Match(tag);
            return match.Success && !HasRepeatedSubtags(match, "variant") && !HasRepeatedSubtags(match, "singleton")
                ? match.Groups["base"].Value
                : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gets the length of the language subtag of a concrete base tag.
    /// </summary>
    /// <param name="tag">The base tag.</param>
    /// <returns>The subtag length.</returns>
    internal static int LanguageLength(string tag)
    {
        var separator = tag.IndexOf('-');
        return separator < 0 ? tag.Length : separator;
    }

    static bool HasRepeatedSubtags(Match match, string group)
    {
        var captures = match.Groups[group].Captures;
        return captures.Count > 1 && captures.Select(capture => capture.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count() != captures.Count;
    }

    [GeneratedRegex(@"\A(?<base>(?:[A-Za-z]{2,3}(?:-[A-Za-z]{3}){0,3}|[A-Za-z]{4,8})(?:-[A-Za-z]{4})?(?:-(?:[A-Za-z]{2}|[0-9]{3}))?(?:-(?<variant>[A-Za-z0-9]{5,8}|[0-9][A-Za-z0-9]{3}))*)(?:-(?<singleton>[A-WY-Za-wy-z0-9])(?:-[A-Za-z0-9]{2,8})+)*(?:-[xX](?:-[A-Za-z0-9]{1,8})+)?\z", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 100)]
    private static partial Regex ConcreteTag();
}
