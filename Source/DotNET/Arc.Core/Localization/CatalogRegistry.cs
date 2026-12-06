// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>An immutable set of ordered message registrations.</summary>
internal sealed class CatalogRegistry
{
    readonly string _default;
    readonly ILookup<string, Layer> _layers;
    readonly Layer[] _builtin;

    /// <summary>Initializes a new instance of the <see cref="CatalogRegistry"/> class.</summary>
    /// <param name="artifact">The root of the compiled catalog.</param>
    /// <param name="allowPack">Whether to accept synthetic pack registrations for conformance tests.</param>
    internal CatalogRegistry(JsonElement artifact, bool allowPack = false)
    {
        var fields = artifact.Fields("version", "defaultLocale", "unicodeNotice", "profiles", "layers");
        _ = fields["version"].Integer(1, 1);
        _ = fields["unicodeNotice"].Text();
        _default = Tag(fields["defaultLocale"]);
        var profiles = fields["profiles"].Map(node =>
        {
            var profile = new CatalogNumberProfile(node);
            return new CatalogProgram(profile.GroupedFormatter(), profile.CardinalSelector());
        });
        var layers = fields["layers"].Items().Select(node =>
        {
            var layer = node.Fields("locale", "source", "messages");
            var locale = Tag(layer["locale"]);
            var source = layer["source"].Text();
            CatalogJson.Require(source == "app" || (source == "builtin" && locale == "en") || (allowPack && source == "pack"));
            CatalogJson.Require(profiles.TryGetValue(locale, out var program));
            return new Layer(locale, source, layer["messages"].Map(program!.Read));
        }).Reverse().ToArray();
        _layers = layers.Where(layer => layer.Source != "builtin").OrderBy(layer => layer.Source != "app").ToLookup(layer => layer.Locale, StringComparer.OrdinalIgnoreCase);
        _builtin = layers.Where(layer => layer.Source == "builtin").ToArray();
    }

    /// <summary>Resolves a single ID, skipping unrenderable entries.</summary>
    /// <param name="id">The case-sensitive message ID.</param>
    /// <param name="arguments">Named arguments for this message only.</param>
    /// <param name="tag">The caller’s requested language tag.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal (string Text, string Locale)? Render(string id, IReadOnlyDictionary<string, object?> arguments, string? tag)
    {
        var tags = Parents(tag).Concat(Parents(_default)).Append("en").Distinct(StringComparer.OrdinalIgnoreCase);
        var args = new Dictionary<string, object?>(arguments, StringComparer.Ordinal);
        foreach (var layer in tags.SelectMany(locale => _layers[locale]).Concat(_builtin))
        {
            if (layer.Messages.TryGetValue(id, out var program) && program(args, null) is { } text) return (text, layer.Locale);
        }
        return null;
    }

    static string Tag(JsonElement field)
    {
        var tag = field.Text();
        CatalogJson.Require(LanguageTag.GetBase(tag) == tag);
        return tag;
    }

    static IEnumerable<string> Parents(string? tag)
    {
        for (var current = LanguageTag.GetBase(tag); current != null;)
        {
            yield return current;
            var index = current.LastIndexOf('-');
            current = index < 0 ? null : current[..index];
        }
    }

    sealed record Layer(string Locale, string Source, Dictionary<string, CatalogProgram.Render> Messages);
}
