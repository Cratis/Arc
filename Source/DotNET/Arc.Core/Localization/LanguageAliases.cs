// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Localization;

/// <summary>
/// A case-insensitive, cycle-free set of explicit UI tag aliases.
/// </summary>
/// <param name="aliases">Validated alias base tags.</param>
internal sealed class LanguageAliases(Dictionary<string, string> aliases)
{
    /// <summary>
    /// Copies and validates alias keys, targets, and their rewrite paths.
    /// </summary>
    /// <param name="entries">The configured aliases.</param>
    /// <returns>The alias set, or null for an invalid configuration.</returns>
    internal static LanguageAliases? Create(IDictionary<string, string>? entries)
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (entries is not null)
        {
            foreach (var (source, target) in entries)
            {
                if (LanguageTag.GetBase(source) != source || target is null || LanguageTag.GetBase(target) != target || !aliases.TryAdd(source, target))
                {
                    return null;
                }
            }
        }

        var result = new LanguageAliases(aliases);
        var hasLanguageCycle = aliases.Keys.Any(key => !key.Contains('-') && result.HasLanguageCycle(key));
        return hasLanguageCycle || aliases.Keys.Any(result.HasCycle) ? null : result;
    }

    /// <summary>
    /// Follows whole-tag or language aliases until the final base tag is reached.
    /// </summary>
    /// <param name="tag">The original base tag.</param>
    /// <returns>The resolved base tag.</returns>
    internal string Resolve(string tag)
    {
        while (Rewrite(tag) is { } target)
        {
            tag = target;
        }

        return tag;
    }

    string? Rewrite(string tag)
    {
        if (aliases.TryGetValue(tag, out var exact))
        {
            return exact;
        }

        var length = LanguageTag.LanguageLength(tag);
        return length < tag.Length && aliases.TryGetValue(tag[..length], out var language) ? language + tag[length..] : null;
    }

    bool HasLanguageCycle(string language)
    {
        // A retained suffix can bypass every whole-tag alias, so check the language-only graph first.
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (aliases.TryGetValue(language, out var target))
        {
            if (!visited.Add(language))
            {
                return true;
            }

            language = target[..LanguageTag.LanguageLength(target)];
        }

        return false;
    }

    bool HasCycle(string source)
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Any other cycle has to pass through a configured whole-tag key.
        var current = source;
        while (Rewrite(current) is { } target)
        {
            if (!visited.Add(current))
            {
                return true;
            }

            current = target;
        }

        return false;
    }
}
