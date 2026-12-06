// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Localization;

internal static class LocalizationVectors
{
    /// <summary>
    /// Categories of the shared specification that this runner executes.
    /// </summary>
    static readonly string[] _executedCategories = ["tag", "accept-language", "stream", "cookie", "response-headers", "message", "catalog"];

    /// <summary>
    /// Categories this runner deliberately does not execute: .NET has no reader for the frontend's <c>localization.json</c>,
    /// and no catalog packs. Remove an entry in the same change that adds its implementation.
    /// </summary>
    internal static readonly string[] SkippedCategories = ["policy", "pack-manifest"];

    internal static Dictionary<string, JsonElement> Load(params string[] categories)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var cases = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var counts = _executedCategories.Concat(SkippedCategories).ToDictionary(category => category, _ => 0, StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var directory = Path.Combine(AppContext.BaseDirectory, "localization");
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            foreach (var element in JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(file), options)!)
            {
                var id = element.GetProperty("id").GetString()!;
                var category = element.GetProperty("category").GetString()!;
                if (!counts.TryGetValue(category, out var count))
                {
                    throw new InvalidDataException($"{file}: case {id} has category {category}, which is neither executed nor skipped.");
                }

                if (string.IsNullOrWhiteSpace(id) || !ids.Add(id))
                {
                    throw new InvalidDataException($"{file}: duplicate case ID {id}.");
                }

                counts[category] = count + 1;
                if (categories.Contains(category))
                {
                    cases.Add(id, element);
                }
            }
        }

        var empty = counts.Where(category => category.Value == 0).Select(category => category.Key).ToArray();
        return empty.Length == 0 ? cases : throw new InvalidDataException($"No localization vectors found for: {string.Join(", ", empty)}.");
    }
}
