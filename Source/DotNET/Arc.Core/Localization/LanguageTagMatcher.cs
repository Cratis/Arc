// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>
/// Matches UI language tags without native best-fit or implicit aliases.
/// </summary>
/// <param name="supported">The ordered supported tags with their configured spelling.</param>
/// <param name="aliases">The explicit aliases.</param>
internal sealed class LanguageTagMatcher(string[] supported, LanguageAliases aliases)
{
    readonly Dictionary<string, string> _supported = supported.ToDictionary(tag => tag, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Matches a concrete UI tag, for example a stream hint or an explicit provider's choice.
    /// </summary>
    /// <param name="tag">The concrete tag.</param>
    /// <returns>The supported tag, or null if no tag matches.</returns>
    internal string? Match(string? tag) => LanguageTag.GetBase(tag) is { } candidate ? MatchBase(candidate, _ => true) : null;

    /// <summary>
    /// Matches a validated base tag while respecting the eligibility determined by the caller.
    /// </summary>
    /// <param name="candidate">The base tag.</param>
    /// <param name="isEligible">Whether a supported tag may be selected.</param>
    /// <returns>The supported tag, or null if no eligible tag matches.</returns>
    internal string? MatchBase(string candidate, Func<string, bool> isEligible)
    {
        if (Exact(candidate, isEligible) is { } exact)
        {
            return exact;
        }

        var aliased = aliases.Resolve(candidate);
        if (Exact(aliased, isEligible) is { } alias)
        {
            return alias;
        }

        var parent = aliased;
        while (parent.LastIndexOf('-') is var separator && separator >= 0)
        {
            parent = parent[..separator];
            if (Exact(parent, isEligible) is { } match)
            {
                return match;
            }
        }

        var prefix = aliased + "-";
        return supported.Where(tag => tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray() is [var descendant] && isEligible(descendant)
            ? descendant
            : null;
    }

    string? Exact(string tag, Func<string, bool> isEligible) =>
        _supported.TryGetValue(tag, out var supportedTag) && isEligible(supportedTag) ? supportedTag : null;
}
