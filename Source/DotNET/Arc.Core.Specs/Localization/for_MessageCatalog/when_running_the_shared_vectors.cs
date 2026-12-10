// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Localization.for_MessageCatalog;

public class when_running_the_shared_vectors
{
    static readonly Dictionary<string, JsonElement> _vectors = LocalizationVectors.Load("catalog", "message");
    static readonly JsonElement _fixture = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "portable", "portable-vectors.json")));
    static readonly Dictionary<string, JsonElement> _compiled = _fixture.GetProperty("cases").EnumerateArray().ToDictionary(item => item.GetProperty("id").GetString()!);

    public static TheoryData<string> Cases() => _vectors.Keys.ToHashSet().SetEquals(_compiled.Keys) ? new(_vectors.Keys) : throw new InvalidDataException("Compiled case IDs differ from the pinned vectors.");

    [Theory]
    [MemberData(nameof(Cases))]
    public void should_render_the_expected_result(string id)
    {
        var spec = _vectors[id];
        var compiled = _compiled[id];
        var layers = compiled.GetProperty("layers").EnumerateArray().ToList();
        var catalog = spec.GetProperty("category").GetString() == "catalog";
        if (catalog) layers.Add(_fixture.GetProperty("builtin"));
        var artifact = JsonSerializer.SerializeToElement(new { version = 1, defaultLocale = compiled.GetProperty("defaultLocale"), unicodeNotice = _fixture.GetProperty("unicodeNotice"), profiles = _fixture.GetProperty("profiles"), layers });
        var registry = new CatalogRegistry(artifact, allowPack: true);
        var args = spec.TryGetProperty("args", out var values) ? values.EnumerateObject().ToDictionary(item => item.Name, item => Argument(item.Value)) : [];
        var result = registry.Render(catalog ? spec.GetProperty("messageId").GetString()! : "message", args, spec.GetProperty(catalog ? "tag" : "locale").GetString());
        var expected = spec.GetProperty("expect");
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(result);
        }
        else
        {
            Assert.NotNull(result);
            Assert.Equal((catalog ? expected : spec).GetProperty("locale").GetString(), result.Value.Locale);
            if (!catalog || expected.TryGetProperty("text", out _)) Assert.Equal(catalog ? expected.GetProperty("text").GetString() : expected.GetString(), result.Value.Text);
            else Assert.NotEmpty(result.Value.Text);
        }
    }

    [Theory]
    [InlineData("en", 1.0004, "1/one")]
    [InlineData("en", 1.0005, "1.001/other")]
    [InlineData("hi", 12345678.5, "1,23,45,678.5/other")]
    [InlineData("ar-EG", -1234.5, "\u061c-١٬٢٣٤٫٥/other")]
    [InlineData("fa", -1234.5, "\u200e−۱٬۲۳۴٫۵/other")]
    [InlineData("nb", -1234.5, "−1\u00a0234,5/other")]
    [InlineData("pt-PT", 1234, "1234/other")]
    [InlineData("pt-PT", 10000, "10\u00a0000/other")]
    [InlineData("pl", 22, "22/few")]
    [InlineData("fr", 12345.5, "12\u202f345,5/other")]
    public void should_use_the_pinned_number_symbols_grouping_and_cardinals(string tag, double number, string expected)
    {
        var artifact = JsonSerializer.SerializeToElement(new { version = 1, defaultLocale = "en", unicodeNotice = _fixture.GetProperty("unicodeNotice"), profiles = _fixture.GetProperty("profiles"), layers = _fixture.GetProperty("parity") });
        var registry = new CatalogRegistry(artifact);
        var result = registry.Render("parity", new Dictionary<string, object?> { ["n"] = number }, tag);
        Assert.Equal(expected, result?.Text);
    }

    static object? Argument(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
        JsonValueKind.Null => null,
        _ => value
    };
}
